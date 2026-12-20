namespace Rtc.Web.Pages.Admin;

/// <summary>A live preview of a public page as the form being edited would show it, rendered by <c>_SitePreview</c> and run by <c>Scripts/admin/site-preview.ts</c>.</summary>
/// <param name="Url">The page's handler that returns the preview (<see cref="Shared.SitePreviewDocument"/>).</param>
/// <param name="Post">Posts the page's form, so the preview shows unsaved changes; false fetches what is saved.</param>
/// <param name="Note">A line under the title; null with none.</param>
public sealed record SitePreview( string Title, string Url, bool Post, string? Note = null, IReadOnlyList<SitePreview.Choice>? Choices = null )
{
	public sealed record Choice( string Group, string Value, string Label );
}
