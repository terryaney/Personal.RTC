namespace Rtc.Web.Pages.Admin;

/// <summary>One breadcrumb link between a section and the current page, set by a page as <c>ViewData["Crumbs"]</c>.</summary>
/// <param name="ShortText">Shown instead of <paramref name="Text"/> below the md breakpoint; null to keep <paramref name="Text"/>.</param>
public sealed record Crumb( string Text, string? Url, string? ShortText = null )
{
	public const string ViewDataKey = "Crumbs";

	/// <summary>The current page's crumb text when it differs from <c>ViewData["Title"]</c>, e.g. the update being edited.</summary>
	public const string TitleViewDataKey = "CrumbTitle";
}
