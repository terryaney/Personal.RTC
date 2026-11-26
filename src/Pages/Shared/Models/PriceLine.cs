namespace Rtc.Web.Pages.Shared;

/// <summary>One line of a price list (<c>Shared/Public/_PriceList</c>): name, dotted leader, price.</summary>
/// <param name="Path">App-relative; null for a name that links nowhere.</param>
/// <param name="Price">"$144", "Free"; null with no price.</param>
/// <param name="Note">Small type after the price: "/9 week session", "and up", "/ $28 public"; null with none.</param>
/// <param name="IsCurrent">The page's own row, highlighted and unlinked.</param>
/// <param name="Detail">A short line under the name: "Mon–Fri 8am–4pm"; null with none.</param>
public sealed record PriceLine( string Name, string? Path, string? Price, string? Note, bool IsCurrent = false, string? Detail = null );
