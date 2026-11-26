namespace Rtc.Web.Pages.Shared;

/// <summary>One link in a ruled list (<c>Shared/Public/_LinkList</c>).</summary>
/// <param name="Path">App-relative or absolute; null for text that links nowhere.</param>
/// <param name="External">Opens in a new tab.</param>
public sealed record LinkItem( string Text, string? Path, bool External = false );
