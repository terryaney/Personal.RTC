using System.Text.Json;

namespace Rtc.Web.Pages.Admin;

/// <summary>A bulleted list under a confirm dialog's text; each place links to the page that edits it when it has a <see cref="Item.Url"/>.</summary>
public sealed record ConfirmList( IReadOnlyList<ConfirmList.Item> Items )
{
	public sealed record Item( string Text, string? Url );

	public const string RemovedFromTitle = "Removed From the Following";

	public string Title { get; init; } = RemovedFromTitle;

	/// <summary>The value of the form's <c>data-confirm-list</c>, which <c>confirm.ts</c> reads.</summary>
	public string Json => JsonSerializer.Serialize( Items, new JsonSerializerOptions( JsonSerializerDefaults.Web ) );

	/// <returns>Null with no places, so the form has no list.</returns>
	public static ConfirmList? From( IEnumerable<Item> items ) => items.ToList() is { Count: > 0 } list ? new( list ) : null;
}
