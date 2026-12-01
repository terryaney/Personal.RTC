using Rtc.Web.Pages.Admin.History;

namespace Rtc.Web.Pages.Admin.Maintenance;

/// <summary>Which requests edit a brochure draft: a site's checklist sections, their child pages and their History, while that site has a draft.</summary>
public static class DraftPages
{
	/// <returns>The site whose draft the request's <see cref="RtcDbContext"/> opens; null for live.</returns>
	public static string? SiteFor( HttpContext http, BrochureDrafts drafts )
	{
		var site = AdminSite.FromRoute( http );
		if ( site is not ( AdminSite.Indoor or AdminSite.Outdoor ) ) return null;

		var page = http.GetEndpoint()?.Metadata.GetMetadata<HistoryOwner>()?.Page ?? http.GetRouteValue( "page" ) as string;
		if ( page is null || !IsDrafted( site, page ) || Seasons.IndexModel.IsExceptionHistory( http, page ) ) return null;

		return drafts.Exists( site ) ? site : null;
	}

	/// <returns>True for the site's own dashboard, or a page in the folder of a section on its Seasonal Maintenance checklist that isn't one of <see cref="SiteSections.LivePages"/>.</returns>
	public static bool IsDrafted( string siteCode, string page ) =>
		page == Area.IndexModel.PageName || !SiteSections.LivePages.Contains( page ) && SiteSections.ForSite( siteCode ).Any( s => s.Checklist is not null && page.StartsWith( s.Page[ ..( s.Page.LastIndexOf( '/' ) + 1 ) ], StringComparison.Ordinal ) );
}
