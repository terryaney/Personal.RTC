namespace Rtc.Web.Pages.Shared;

/// <summary>An inner page's header (<c>Shared/Public/_PageHead</c>): crumbs, the site tag, the title and the lede; the page adds what follows inside the same header.</summary>
/// <param name="SiteCode">"indoor", "outdoor"; null shows no site tag.</param>
/// <param name="SiteName">The tag's text: "Indoor Site", "Indoor · Sep 1 – May 31".</param>
/// <param name="LedeHtml">Rendered staff text; empty with none.</param>
/// <param name="SiteClosed">Greys the tag.</param>
public sealed record PageHead( IReadOnlyList<PageHead.Crumb> Crumbs, string Title, string? SiteCode, string? SiteName, string LedeHtml, bool SiteClosed = false )
{
	/// <param name="Path">App-relative; null for a crumb that isn't a link.</param>
	public sealed record Crumb( string Text, string? Path = null );
}
