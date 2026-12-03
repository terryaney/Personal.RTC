using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Home;
using Rtc.Web.Pages.Programs;
using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.Sites;

public sealed class SiteModel( RtcDbContext db, TimeProvider time, SiteValuesCache valuesCache ) : PageModel
{
	public PublicLayout.SiteInfo Site { get; private set; } = null!;

	/// <summary>"Indoor · Sep 1 - May 31" from the season covering today; "Outdoor · Closed" with none.</summary>
	public string Tag { get; private set; } = "";

	public bool InSeason { get; private set; }

	public SiteToday.View Today { get; private set; } = null!;

	public IReadOnlyList<KeyFacts.Fact> Facts { get; private set; } = [];

	/// <summary>The site's Summary, rendered.</summary>
	public string SummaryHtml { get; private set; } = "";

	/// <summary>The address on one line; null with none.</summary>
	public string? Address { get; private set; }

	public string? MapUrl { get; private set; }

	public int Courts { get; private set; }

	public int BookingWindowDays { get; private set; }

	public IReadOnlyList<HoursTable.Season> Hours { get; private set; } = [];

	public CourtFees.View Fees { get; private set; } = null!;

	public Dues.View Membership { get; private set; } = null!;

	public string? Registration { get; private set; }

	public IReadOnlyList<LinkItem> Juniors { get; private set; } = [];

	/// <summary>Adult programs, then Senior.</summary>
	public IReadOnlyList<LinkItem> Adults { get; private set; } = [];

	/// <summary>The site's Site Page photos, in list order.</summary>
	public IReadOnlyList<IndexModel.ClubPhoto> Photos { get; private set; } = [];

	public async Task<IActionResult> OnGetAsync( string site )
	{
		var today = ClubTime.Today( time );
		var code = site.ToLowerInvariant();

		var sites = await db.Sites.AsNoTracking().Include( s => s.BrochureDocument ).OrderBy( s => s.Id ).ToListAsync();
		var row = sites.SingleOrDefault( s => s.Code == code );
		if ( row is null ) return NotFound();

		var hours = await SiteHours.LoadAsync( db, today, today.AddDays( HomeHero.LookAheadDays ) );
		var seasons = await db.SiteSeasons.AsNoTracking().Where( s => s.SiteId == row.Id ).ToListAsync();
		var seasonIds = seasons.Select( s => s.Id ).ToList();
		var seasonHours = ( await db.SeasonHours.AsNoTracking().Where( h => seasonIds.Contains( h.SeasonId ) ).ToListAsync() ).ToLookup( h => h.SeasonId );
		var rates = await db.CourtRates.AsNoTracking().Where( r => r.SiteId == row.Id && !r.IsDeleted ).OrderBy( r => r.Sort ).ToListAsync();
		var dues = await db.MembershipDues.AsNoTracking().Where( d => d.SiteId == row.Id && !d.IsDeleted ).OrderBy( d => d.Sort ).ToListAsync();
		var programs = await db.SitePrograms.AsNoTracking().Where( p => p.SiteId == row.Id && p.Active && !p.IsDeleted && !p.Hidden ).OrderBy( p => p.Sort ).ToListAsync();
		var values = valuesCache.Get( db ).Texts( row.Code );
		string pathBase = Request.PathBase;

		var covering = seasons.FirstOrDefault( s => s.FirstDate <= today && s.LastDate >= today );


		Site = PublicLayout.Info( row );
		InSeason = covering is not null;
		Tag = covering is null ? $"{Site.ShortName} · Closed" : $"{Site.ShortName} · {covering.FirstDate:MMM d} - {covering.LastDate:MMM d}";
		Today = SiteToday.For( row, sites, hours, today );
		SummaryHtml = StaffText.Render( row.Summary, values, false, pathBase ).Html;
		Address = row.Address?.Replace( "\n", ", " );
		MapUrl = row.MapUrl;
		Courts = await db.Courts.CountAsync( c => c.SiteId == row.Id );
		BookingWindowDays = row.BookingWindowDays;
		Hours = HoursTable.For( seasons, seasonHours, today );
		Fees = CourtFees.For( row, rates, values, pathBase, today );
		Membership = Dues.For( row, dues );
		Registration = KeyFacts.Registration( row, today );
		Facts = BuildFacts();

		LinkItem Link( SiteProgram p ) => new( p.Name, $"~/{row.Code}/programs/{p.Slug}" );
		Juniors = [ .. programs.Where( p => p.Group == ProgramGroup.Junior ).Select( Link ) ];
		Adults = [ .. programs.Where( p => p.Group != ProgramGroup.Junior ).OrderBy( p => p.Group ).ThenBy( p => p.Sort ).Select( Link ) ];

		Photos = await db.Photos.AsNoTracking()
			.Where( p => p.List == PhotoList.SitePage && p.SiteId == row.Id && p.Active && !p.MediaFile.IsDeleted )
			.OrderBy( p => p.Sort )
			.Select( p => new IndexModel.ClubPhoto( "~/" + p.MediaFile.FilePath, "~/" + ( p.MediaFile.ThumbPath ?? p.MediaFile.FilePath ), p.MediaFile.Caption, p.MediaFile.Focus ) )
			.ToListAsync();

		return Page();

		List<KeyFacts.Fact> BuildFacts()
		{
			var facts = new List<KeyFacts.Fact>();
			var hourly = Fees.Lines.Where( l => l.Price?.EndsWith( "/hr" ) == true ).Select( l => l.Price![ ..^3 ] ).ToList();
			var guest = row.GuestFeeCents is { } cents ? ProgramCost.Money( cents ) : null;

			facts.Add( hourly.Count > 0
				? new KeyFacts.Fact( "Court Time", $"{string.Join( "-", hourly.Distinct() )}/hr", Note: guest is null ? null : $"Non-members add {guest}" )
				: new KeyFacts.Fact( "Court Time", guest is null ? "Included" : $"{guest} Guest Fee", Note: "Members’ time is included" ) );

			var other = Today.IsOpen || Today.CourtsPath is not null ? null : sites.FirstOrDefault( s => s.Id != row.Id && hours.For( s.Id, today ).InSeason );

			facts.Add( other is null
				? new KeyFacts.Fact( "Book a Court", row.Phone ?? "", PublicLayout.PhoneHref( row.Phone ), $"Up to {row.BookingWindowDays} days ahead" )
				: new KeyFacts.Fact( "Book a Court", $"At the {other.Name}", $"~/{other.Code}", other.Phone ) );

			if ( Membership.From is not null ) facts.Add( new KeyFacts.Fact( "Membership", $"From {Membership.From}", Note: row.Code == "indoor" ? "Outdoor Site included" : "Included with Indoor membership" ) );

			if ( Registration is not null ) facts.Add( new KeyFacts.Fact( "Registration", Registration, Note: $"See {Site.ShortName} Programs", NoteHref: "#programs" ) );

			return facts;
		}
	}
}
