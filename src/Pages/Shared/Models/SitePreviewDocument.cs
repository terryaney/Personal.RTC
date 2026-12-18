using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Rtc.Web.Pages.Shared;

/// <summary>A public partial on its own page with the public stylesheet and scripts, for an admin page's live preview (<c>_SitePreviewDocument</c>).</summary>
/// <param name="Partial">The public partial, e.g. <c>Public/_ProPage</c>.</param>
/// <param name="Model">The partial's model; null shows <paramref name="Empty"/> instead.</param>
/// <param name="Empty">Why there's nothing to preview yet.</param>
public sealed record SitePreviewDocument( string Partial, object? Model, string? Empty = null )
{
	public static PartialViewResult Result( PageModel page, string partial, object? model, string? empty = null ) =>
		page.Partial( "_SitePreviewDocument", new SitePreviewDocument( partial, model, empty ) );

	public static PartialViewResult Nothing( PageModel page, string empty ) => Result( page, "", null, empty );
}
