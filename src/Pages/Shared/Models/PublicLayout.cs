using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Shared;

/// <summary>What the public layout's utility strip, menu and footer show, read once per page.</summary>
public sealed class PublicLayout
{
	public const string ClubName = "Rochester Tennis Connection";
	public const string Email = "manager@rochestertennis.com";
	public const string FacebookUrl = "https://www.facebook.com/RochesterTennisConnectionRTC/";
	public const string InstagramUrl = "https://www.instagram.com/rochestertennisconnection/";

	/// <summary>ViewData key a page sets to the main menu item it belongs under (<see cref="Nav"/>), which the menu marks current.</summary>
	public const string NavViewData = "Nav";

	/// <summary>ViewData key a page sets to an <see cref="EditLink"/> for the admin page that edits what it shows; the footer offers it to staff who edit content.</summary>
	public const string EditViewData = "EditLink";

	/// <param name="Name">"Junior Development", shown as "Edit Junior Development".</param>
	/// <param name="Url">The admin page, already resolved.</param>
	public sealed record EditLink( string Name, string Url );

	public static class Nav
	{
		public const string Home = "home";
		public const string Facilities = "facilities";
		public const string Programs = "programs";
		public const string Pros = "pros";
		public const string Events = "events";
		public const string Courts = "courts";
	}

	/// <param name="ShortName">"Indoor", "Outdoor".</param>
	/// <param name="PhoneHref">The <c>tel:</c> link, or null with no phone.</param>
	/// <param name="BrochureFileName">The brochure's <c>/documents/{FileName}</c> name, or null with none.</param>
	public sealed record SiteInfo( string Code, string Name, string ShortName, string? Phone, string? PhoneHref, IReadOnlyList<string> AddressLines, string? BrochureFileName );

	public sealed record ProgramLink( string Name, string Slug );

	/// <param name="Adults">The Adult group's programs, then the Senior group's.</param>
	public sealed record ProgramMenu( SiteInfo Site, IReadOnlyList<ProgramLink> Juniors, IReadOnlyList<ProgramLink> Adults );

	/// <summary>Indoor, then Outdoor.</summary>
	public required IReadOnlyList<SiteInfo> Sites { get; init; }

	/// <summary>The current season's site's programs, which the Programs menu lists first.</summary>
	public required ProgramMenu Current { get; init; }

	/// <summary>The other site's programs, under the menu's "{Site} Programs" item.</summary>
	public required ProgramMenu Other { get; init; }

	/// <summary>"Indoor open today 8:00am-10:00pm", for the current season's site.</summary>
	public required string TodayStatus { get; init; }

	public sealed record CourtSite( SiteInfo Site, bool CanClose, bool CanReopen );
	public required IReadOnlyList<CourtSite> CourtSites { get; init; }
	public bool RainPlanOn { get; init; }

	public required int Year { get; init; }

	/// <summary>Staff who make bookings: today's Staff Actions Needed rows at the current season's site, for the Court Availability badge; null for anyone else.</summary>
	public int? StaffActions { get; init; }

	/// <param name="staff">Signed in with the Bookings policy: <see cref="StaffActions"/> is counted.</param>
	public static async Task<PublicLayout> LoadAsync( RtcDbContext db, TimeProvider time, bool staff = false )
	{
		var now = ClubTime.Now( time );
		var today = DateOnly.FromDateTime( now );

		var sites = await db.Sites.AsNoTracking().Include( s => s.BrochureDocument ).OrderBy( s => s.Id ).ToListAsync();
		var currentCode = await CurrentSeason.TodayAsync( db, sites, today );
		var current = sites.Single( s => s.Code == currentCode );
		var other = sites.First( s => s.Code != currentCode );

		var programs = await db.SitePrograms.AsNoTracking()
			.Where( p => p.Active && !p.IsDeleted && !p.Hidden )
			.OrderBy( p => p.Sort )
			.Select( p => new { p.SiteId, p.Group, p.Name, p.Slug } )
			.ToListAsync();

		ProgramMenu Menu( Site site )
		{
			var ofSite = programs.Where( p => p.SiteId == site.Id ).ToList();

			return new ProgramMenu(
				Info( site ),
				[ .. ofSite.Where( p => p.Group == ProgramGroup.Junior ).Select( p => new ProgramLink( p.Name, p.Slug ) ) ],
				[ .. ofSite.Where( p => p.Group != ProgramGroup.Junior ).OrderBy( p => p.Group ).Select( p => new ProgramLink( p.Name, p.Slug ) ) ]
			);
		}

		var hours = await SiteHours.LoadAsync( db, today, today );
		var day = hours.For( current.Id, today );
		var shortName = ShortName( current );
		var courtSites = new List<CourtSite>();
		if ( staff )
		{
			var slot = TimeOnly.FromTimeSpan( TimeSpan.FromMinutes( Courts.BookingDialog.CurrentSlot( now ) ) );
			foreach ( var site in sites )
			{
				var siteDay = hours.For( site.Id, today );
				if ( !siteDay.InSeason ) continue;

				var reopen = siteDay.Exceptions.Any( e => e.IsCloseNow && e.FirstDate == today );
				courtSites.Add( new CourtSite( Info( site ), !reopen && siteDay.Ranges.Any( r => r.Closes > slot ), reopen ) );
			}
		}

		return new PublicLayout
		{
			Sites = [ .. sites.Select( Info ) ],
			Current = Menu( current ),
			Other = Menu( other ),
			TodayStatus = day.IsOpen ? $"{shortName} open today {SiteHours.Format( day.Ranges )}"
				: day.InSeason ? $"{shortName} closed today"
				: $"{shortName} closed for the season",
			CourtSites = courtSites,
			RainPlanOn = staff && await Courts.CourtsModel.RainPlanQuery( db, today ).AnyAsync(),
			Year = today.Year,
			StaffActions = staff ? await Courts.PaymentNeeded.StaffActionsAsync( db, current.Id, today ) : null
		};
	}

	public static SiteInfo Info( Site site ) => new(
		site.Code,
		site.Name,
		ShortName( site ),
		site.Phone,
		PhoneHref( site.Phone ),
		site.Address?.Split( '\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries ) ?? [],
		site.BrochureDocument is { } brochure ? brochure.FileName : null
	);

	/// <returns>"Indoor", "Outdoor".</returns>
	public static string ShortName( Site site ) => site.Name.Replace( " Site", "" );

	/// <returns>The <c>tel:</c> link, or null when the phone isn't a 10-digit US number.</returns>
	public static string? PhoneHref( string? phone )
	{
		var digits = new string( phone?.Where( char.IsAsciiDigit ).ToArray() );

		return digits.Length switch
		{
			10 => $"tel:+1{digits}",
			11 when digits[ 0 ] == '1' => $"tel:+{digits}",
			_ => null
		};
	}
}
