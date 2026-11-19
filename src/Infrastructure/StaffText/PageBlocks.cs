namespace Rtc.Web.Infrastructure;

/// <summary>The <see cref="PageText"/> blocks public pages show; staff edit their text, never the list. With none for a site, its Page Text section is hidden.</summary>
public static class PageBlocks
{
	/// <param name="Page">The public page that shows the block: <c>site</c> for a site's own page.</param>
	/// <param name="SiteCodes">The sites that have this block; empty for a club-wide block.</param>
	public sealed record Block( string Page, string Key, string Title, string ShownOn, IReadOnlyList<string> SiteCodes );

	public const string SitePage = "site";

	public static readonly IReadOnlyList<Block> All = [];

	public static Block? Find( string page, string key ) => All.FirstOrDefault( b => b.Page == page && b.Key == key );

	public static IEnumerable<Block> ForSite( string siteCode ) => All.Where( b => b.SiteCodes.Contains( siteCode ) );
}
