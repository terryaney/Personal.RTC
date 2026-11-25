using Microsoft.AspNetCore.Mvc;

namespace Rtc.Web.Pages.Admin.WhatsNew;

/// <summary>An update's name, editor and settings pages, shared by the list's row menu, the editors' buttons and the crumbs.</summary>
public static class UpdateLinks
{
	public const string ShowOnBanner = "Show On Banner";
	public const string ManageBanner = "Manage Banner";
	public const string FeatureOnHomePage = "Feature On Home Page";
	public const string ManageFeature = "Manage Home Page Feature";
	public const string BannerTip = "Shown in the home page banner";
	public const string FeatureTip = "Featured in What's New";

	/// <returns>"{event title} · {event date}" for an event update, else the update's title.</returns>
	public static string Name( Update update ) => update.EventOccurrence is { } linked ? EventName( linked ) : update.Title;

	/// <returns>The occurrence picker's text, e.g. "Adult Doubles Tournament · 2026"; its event must be loaded.</returns>
	public static string EventName( EventOccurrence linked ) => linked.FirstDate is { } first ? $"{linked.Event.Title} · {first.Year}" : linked.Event.Title;

	public static string EditUrl( IUrlHelper url, int id, bool isEvent ) =>
		url.Page( isEvent ? "/Admin/WhatsNew/Event" : "/Admin/WhatsNew/Item", new { site = AdminSite.Club, id } )!;

	/// <returns>A handler's URL on an editor page; null for the id would make <c>Url.Page</c> return null when adding.</returns>
	public static string HandlerUrl( IUrlHelper url, string page, int? id, string handler ) =>
		url.Page( page, handler, id is null ? new { site = AdminSite.Club } : new { site = AdminSite.Club, id = (int?)id } )!;

	public static RowMenu.Link Banner( IUrlHelper url, int id, bool isBanner ) => new(
		isBanner ? ManageBanner : ShowOnBanner,
		url.Page( "/Admin/WhatsNew/Banner", new { site = AdminSite.Club, id } )!,
		"admin-i-flag"
	);

	public static RowMenu.Link Feature( IUrlHelper url, int id, bool isFeatured ) => new(
		isFeatured ? ManageFeature : FeatureOnHomePage,
		url.Page( "/Admin/WhatsNew/Feature", new { site = AdminSite.Club, id } )!,
		"admin-i-star"
	);
}
