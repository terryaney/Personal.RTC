using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Admin.Area;

public sealed class IndexModel( RtcDbContext db, BrochureDrafts drafts, TimeProvider time ) : PageModel
{
	public const string PageName = "/Admin/Area/Index";

	/// <param name="Summary">A short count or fact line for the section; empty when there's nothing to say.</param>
	/// <param name="Warning">Something staff must act on, shown in red after the summary; null with none.</param>
	public sealed record SectionRow( string Title, string Url, string Summary, string Icon, string? Warning = null );

	/// <summary>Set to <c>live</c> on a site in Seasonal Maintenance Mode to summarize live instead of the draft.</summary>
	[BindProperty( SupportsGet = true )]
	public string? View { get; set; }

	public string AreaName { get; private set; } = "";

	/// <summary>The site is in Seasonal Maintenance Mode, so the page offers Live | Draft.</summary>
	public bool HasDraft { get; private set; }

	public bool ShowsLive => HasDraft && View == "live";

	public IReadOnlyList<SectionRow> Sections { get; private set; } = [];

	public async Task OnGetAsync()
	{
		var code = AdminSite.FromRoute( HttpContext )!;
		HasDraft = code != AdminSite.Club && drafts.Exists( code );

		// The request's context is the draft while the site has one; the Live view reads live's own copy.
		await using var live = HasDraft ? db.OpenLive() : null;
		var data = ShowsLive ? live! : db;

		var site = code == AdminSite.Club ? null : await data.Sites.AsNoTracking().SingleAsync( s => s.Code == code );
		AreaName = site?.Name ?? AdminSite.ClubName;

		var rows = new List<SectionRow>();
		foreach ( var section in SiteSections.ForArea( code, User ) )
		{
			var summary = site is null ? await ClubSummaryAsync( data, section.Page )
				: section.Page == Seasons.IndexModel.PageName ? await SeasonsSummaryAsync( data, live ?? db, site.Id )
				: await SiteSummaryAsync( data, site, section.Page );
			var warning = site is not null && section.Page == Seasons.IndexModel.PageName ? await OutsideWarningAsync( live ?? db, site.Id ) : null;
			rows.Add( new( section.Title, Url.Page( section.Page, new { site = code } )!, summary, section.Icon, warning ) );
		}

		Sections = rows;
	}

	private static async Task<string> SiteSummaryAsync( RtcDbContext data, Site site, string page ) => page switch
	{
		"/Admin/SiteDetails/Index" => Join( site.Phone, site.Address?.Split( '\n' )[ 0 ] ),
		"/Admin/Membership/Index" => Count( await data.MembershipDues.CountAsync( d => d.SiteId == site.Id && !d.IsDeleted ), "due", "dues" ),
		"/Admin/BookingDetails/Index" => Join(
			Count( await data.CourtRates.CountAsync( r => r.SiteId == site.Id && !r.IsDeleted ), "rate", "rates" ),
			$"{site.BookingWindowDays}-day booking window"
		),
		"/Admin/ProShop/Index" => Join(
			Count( await ProShopGroups( data, site.Id ).CountAsync( g => g.Code == null ), "group", "groups" ),
			await ProShopGroups( data, site.Id ).CountAsync( g => g.Code != null ) is > 0 and var services ? Count( services, "service", "services" ) : null,
			Count( await data.PriceItems.CountAsync( i => !i.IsDeleted && ProShopGroups( data, site.Id ).Any( g => g.Id == i.PriceGroupId ) ), "item", "items" )
		),
		"/Admin/Programs/Index" => Join(
			Count( await data.SitePrograms.CountAsync( p => p.SiteId == site.Id && !p.IsDeleted ), "program", "programs" ),
			await data.SitePrograms.CountAsync( p => p.SiteId == site.Id && !p.IsDeleted && !p.Active ) is > 0 and var disabled ? $"{disabled} disabled" : null,
			site.RegistrationOpens is { } opens ? $"Registration opens {opens:MMM d, yyyy}" : null
		),
		"/Admin/PctGroups/Index" => Count( await data.PctGroups.CountAsync( g => g.SiteId == site.Id && !g.IsDeleted ), "group", "groups" ),
		"/Admin/PageText/Index" => Count( await data.PageTexts.CountAsync( t => t.SiteId == site.Id ), "block", "blocks" ),
		_ => ""
	};

	/// <param name="live">Exceptions always save to live, even while the site has a draft.</param>
	private async Task<string> SeasonsSummaryAsync( RtcDbContext data, RtcDbContext live, int siteId )
	{
		var today = ClubTime.Today( time );
		var upcoming = await live.SiteExceptions.CountAsync( e => e.SiteId == siteId && !e.IsDeleted && e.LastDate >= today );

		return Join(
			Count( await data.SiteSeasons.CountAsync( s => s.SiteId == siteId ), "season", "seasons" ),
			upcoming == 0 ? null : Count( upcoming, "upcoming exception", "upcoming exceptions" )
		);
	}

	/// <returns>"3 bookings outside open hours" while upcoming exceptions leave bookings uncancelled; null with none.</returns>
	private async Task<string?> OutsideWarningAsync( RtcDbContext live, int siteId )
	{
		var today = ClubTime.Today( time );
		var exceptions = await live.SiteExceptions.AsNoTracking().Where( e => e.SiteId == siteId && !e.IsDeleted && e.LastDate >= today ).ToListAsync();
		var ids = ( await Seasons.OutsideHours.ForExceptionsAsync( live, siteId, exceptions, today ) ).Select( r => r.BookingId ).ToHashSet();

		foreach ( var season in await live.SiteSeasons.AsNoTracking().Where( s => s.SiteId == siteId && s.LastDate >= today ).ToListAsync() )
		{
			ids.UnionWith( ( await Seasons.OutsideHours.ForSeasonAsync( live, season, exceptions, today ) ).Select( r => r.BookingId ) );
		}

		return ids.Count == 0 ? null : ids.Count == 1 ? "1 booking outside open hours" : $"{ids.Count} bookings outside open hours";
	}

	private async Task<string> ClubSummaryAsync( RtcDbContext data, string page )
	{
		var today = ClubTime.Today( time );
		switch ( page )
		{
			case "/Admin/Members/Index":
				return Join(
					Count( await data.Members.CountAsync( m => m.MergedIntoMemberId == null && m.Memberships.Any() ), "member", "members" ),
					Count( await data.Members.CountAsync( m => m.MergedIntoMemberId == null && !m.Memberships.Any() ), "guest", "guests" )
				);
			case "/Admin/Reports/Index":
				return Reports.GuestAuditModel.Title;
			case "/Admin/HomePage/Index":
				return Count( await data.Photos.CountAsync( p => p.List == PhotoList.Home && p.Active ), "carousel photo", "carousel photos" );
			case "/Admin/WhatsNew/Index":
				var updates = data.Updates.Where( u => !u.IsDeleted );
				return Join(
					$"{await updates.CountAsync( u => ( u.ShowFrom == null || u.ShowFrom <= today ) && ( u.ShowUntil == null || u.ShowUntil >= today ) )} live",
					$"{await updates.CountAsync( u => u.ShowFrom > today )} scheduled"
				);
			case "/Admin/Events/Index":
				var events = data.Events.Where( e => !e.IsDeleted );
				return Join(
					Count( await events.CountAsync(), "event", "events" ),
					$"{await events.CountAsync( e => e.Occurrences.Any( o => !o.IsDeleted && o.LastDate >= today ) )} coming up"
				);
			case "/Admin/Pros/Index":
				var pros = data.Pros.Where( p => !p.IsDeleted );
				return Join(
					Count( await pros.CountAsync(), "pro", "pros" ),
					await pros.CountAsync( p => !p.Active ) is > 0 and var disabled ? $"{disabled} disabled" : null
				);
			case "/Admin/Media/Index":
				return Join(
					Count( await data.MediaFiles.CountAsync( m => !m.IsDeleted && m.FolderId != null ), "image", "images" ),
					await data.MediaFiles.CountAsync( m => !m.IsDeleted && m.EventOccurrenceId != null ) is > 0 and var eventImages ? $"{eventImages} event images" : null,
					Count( await data.Documents.CountAsync( d => !d.IsDeleted ), "document", "documents" )
				);
			default:
				return "";
		}
	}

	private static IQueryable<PriceGroup> ProShopGroups( RtcDbContext data, int siteId ) =>
		data.PriceGroups.Where( g => g.SiteId == siteId && !g.IsDeleted );

	private static string Count( int count, string one, string many ) => $"{count} {( count == 1 ? one : many )}";

	private static string Join( params string?[] parts ) => string.Join( " · ", parts.Where( p => !string.IsNullOrEmpty( p ) ) );
}
