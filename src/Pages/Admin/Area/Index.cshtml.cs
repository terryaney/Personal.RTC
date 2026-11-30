using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Admin.Area;

public sealed class IndexModel( RtcDbContext db, BrochureDrafts drafts, TimeProvider time ) : PageModel
{
	public const string PageName = "/Admin/Area/Index";

	/// <param name="Summary">A short count or fact line for the section; empty when there's nothing to say.</param>
	public sealed record SectionRow( string Title, string Url, string Summary, string Icon );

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
		await using var live = ShowsLive ? db.OpenLive() : null;
		var data = live ?? db;

		var site = code == AdminSite.Club ? null : await data.Sites.AsNoTracking().SingleAsync( s => s.Code == code );
		AreaName = site?.Name ?? AdminSite.ClubName;

		var rows = new List<SectionRow>();
		foreach ( var section in SiteSections.ForArea( code ) )
		{
			var summary = site is null ? await ClubSummaryAsync( data, section.Page ) : await SiteSummaryAsync( data, site, section.Page );
			rows.Add( new( section.Title, Url.Page( section.Page, new { site = code } )!, summary, section.Icon ) );
		}

		Sections = rows;
	}

	private static async Task<string> SiteSummaryAsync( RtcDbContext data, Site site, string page ) => page switch
	{
		"/Admin/SiteDetails/Index" => Join( site.Phone, site.Address?.Split( '\n' )[ 0 ] ),
		"/Admin/Membership/Index" => Count( await data.MembershipDues.CountAsync( d => d.SiteId == site.Id && !d.IsDeleted ), "due", "dues" ),
		"/Admin/CourtDetails/Index" => Join(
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

	private async Task<string> ClubSummaryAsync( RtcDbContext data, string page )
	{
		var today = ClubTime.Today( time );
		switch ( page )
		{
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
