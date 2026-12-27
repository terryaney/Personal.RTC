using System.Security.Claims;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Account;
using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.Home;

public sealed class IndexModel( RtcDbContext db, TimeProvider time, SiteValuesCache valuesCache, Microsoft.Extensions.Options.IOptionsMonitor<RtcOptions> options ) : PageModel
{
	/// <param name="ThumbUrl">App-relative, like <paramref name="Url"/>.</param>
	/// <param name="Focus">The photo's <see cref="MediaFile.Focus"/>.</param>
	public sealed record ClubPhoto( string Url, string ThumbUrl, string? Caption, int? Focus = null );

	public HomeHero.View Hero { get; private set; } = null!;

	public DateOnly Today { get; private set; }

	public ThisWeek.View Week { get; private set; } = null!;

	/// <summary>The seven days after <see cref="Week"/>'s, swapped in by This Week at RTC's › without a round trip.</summary>
	public ThisWeek.View NextWeek { get; private set; } = null!;

	/// <summary>What's New, and the banner strip under the hero.</summary>
	public WhatsNewBuilder.Section WhatsNew { get; private set; } = null!;

	/// <summary>The schedule alert strip under the banner; empty hides it.</summary>
	public IReadOnlyList<WhatsNewBuilder.BannerLine> Alerts { get; private set; } = [];

	public FindAProgram.View Programs { get; private set; } = null!;

	/// <summary>Indoor, then Outdoor.</summary>
	public IReadOnlyList<SiteCards.Card> Sites { get; private set; } = [];

	/// <summary>At the Club's photos, in the Home Page list's order (<c>Public/_ClubAlbum</c>).</summary>
	public IReadOnlyList<ClubPhoto> Photos { get; private set; } = [];

	/// <summary>Demo only (RTC-11 "Rain plan"): today's Rain Plan closure is saved, so This Week at RTC opens with the Rain Plan box.</summary>
	public bool RainPlanOn { get; private set; }

	/// <summary>App-relative; null when the Rain Plan flyer isn't in Media's Misc folder.</summary>
	public string? RainPlanImageUrl { get; private set; }

	/// <summary>The photo viewer's gallery key for At the Club.</summary>
	public const string ClubGallery = "club";

	/// <returns>At the Club's gallery for the photo viewer.</returns>
	public static PhotoViewer.Gallery ClubGalleryFor( IReadOnlyList<ClubPhoto> photos ) =>
		new( ClubGallery, "At the Club", [ .. photos.Select( p => new PhotoViewer.Photo( p.Url, p.ThumbUrl, p.Caption, p.Focus ) ) ] );

	/// <summary>The page's one photo viewer: What's New's images and At the Club.</summary>
	public PhotoViewer Viewer => new( [ .. WhatsNew.Viewer.Galleries, .. Week.Galleries, .. Photos.Count > 0 ? [ ClubGalleryFor( Photos ) ] : Array.Empty<PhotoViewer.Gallery>() ] );

	public async Task OnGetAsync()
	{
		var now = ClubTime.Now( time );
		var today = DateOnly.FromDateTime( now );
		Today = today;
		var snapshot = valuesCache.Get( db );
		var values = snapshot.Texts( null );

		var sites = await db.Sites.AsNoTracking().Include( s => s.Photo ).OrderBy( s => s.Id ).ToListAsync();
		var currentCode = await CurrentSeason.TodayAsync( db, sites, today );
		var current = sites.Single( s => s.Code == currentCode );
		var hours = await SiteHours.LoadAsync( db, ThisWeek.Monday( today ), today.AddDays( HomeHero.LookAheadDays ) );

		var programs = await db.SitePrograms.AsNoTracking()
			.Where( p => p.Active && !p.IsDeleted && !p.Hidden )
			.OrderBy( p => p.Sort )
			.ToListAsync();

		var bookingsOf = User.MemberId()
			?? ( User.Identity?.IsAuthenticated == true ? ( await MemberPrincipal.FindAsync( db, User.FindFirstValue( ClaimTypes.Email ) ) )?.Id : null );
		Hero = await HomeHero.LoadAsync( db, [ current, .. sites.Where( s => s != current ) ], hours, programs, now, User.MakesBookings(), User.MemberId(), bookingsOf, options.CurrentValue.ShowsCourts( User ) );
		WhatsNew = await WhatsNewBuilder.BuildAsync( db, today, values, preview: false, Request.PathBase );
		Alerts = await ScheduleAlerts.LoadAsync( db, sites, today );
		var dates = await Events.EventList.LoadAsync( db, snapshot, Request.PathBase, today );
		Week = await ThisWeek.LoadAsync( db, current, hours, programs, dates, now );
		NextWeek = await ThisWeek.LoadAsync( db, current, hours, programs, dates, now, next: true );
		Programs = await FindAProgram.LoadAsync( db, current, programs );
		Sites = await SiteCards.LoadAsync( db, sites, values, Request.PathBase, today );

		RainPlanOn = await Courts.CourtsModel.RainPlanQuery( db, today ).AnyAsync();
		if ( RainPlanOn )
		{
			RainPlanImageUrl = await db.MediaFiles.AsNoTracking()
				.Where( m => m.Folder!.Code == MediaFolder.MiscCode && m.FileName == Courts.CourtsModel.RainPlanImage )
				.Select( m => "~/" + m.FilePath )
				.FirstOrDefaultAsync();
		}

		Photos = await ClubPhotosAsync( db );
	}

	/// <returns>At the Club's photos, in the Home Page list's order.</returns>
	public static async Task<IReadOnlyList<ClubPhoto>> ClubPhotosAsync( RtcDbContext db ) =>
		await db.Photos.AsNoTracking()
			.Where( p => p.List == PhotoList.Home && p.Active )
			.OrderBy( p => p.Sort )
			.Select( p => new ClubPhoto( "~/" + p.MediaFile.FilePath, "~/" + ( p.MediaFile.ThumbPath ?? p.MediaFile.FilePath ), p.MediaFile.Caption, p.MediaFile.Focus ) )
			.ToListAsync();
}
