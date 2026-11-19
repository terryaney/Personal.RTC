namespace Rtc.Web.Pages.Admin;

/// <summary>The site pages in the sub-nav, in order; each route's last segment is its title in kebab case.</summary>
public static class SiteSections
{
	/// <param name="ChildTables">Tables whose rows the page lists and edits; their history shows in the page's history.</param>
	public sealed record Section( string Page, string Title, IReadOnlyList<string> ChildTables );

	public static readonly IReadOnlyList<Section> All =
	[
		new( "/Admin/SiteDetails/Index", SiteDetails.IndexModel.Title, [] ),
		new( "/Admin/Membership/Index", Membership.IndexModel.Title, [ nameof( Rtc.Web.Data.MembershipDue ) ] ),
		new( "/Admin/CourtDetails/Index", CourtDetails.IndexModel.Title, [ nameof( Rtc.Web.Data.CourtRate ) ] ),
		new( "/Admin/ProShop/Index", ProShop.IndexModel.Title, [ nameof( Rtc.Web.Data.PriceGroup ), nameof( Rtc.Web.Data.PriceItem ) ] )
	];

	public static Section? Find( string? page ) => All.FirstOrDefault( s => s.Page == page );

	public static string? TitleOf( string? page ) => Find( page )?.Title;
}
