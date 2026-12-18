namespace Rtc.Web.Pages.ServicePages;

/// <summary>What <c>Shared/Public/_GroupSection</c> shows: one price group as a page section.</summary>
/// <param name="Id">The section's id, for in-page links.</param>
/// <param name="Side">The muted note beside the heading; null with none.</param>
/// <param name="BodyFirst">A service's text leads its items; a shop group's text is a note under them.</param>
/// <param name="First">The first section under the page header, which sits closer to it.</param>
public sealed record GroupSection( PriceGroups.Group Group, string Id, string? Side, bool BodyFirst, bool ShowPhotos, bool Mist, bool First )
{
	/// <summary>The Pro Shop page's section for its <paramref name="index"/>th group (0 first).</summary>
	public static GroupSection ForShop( PriceGroups.Group group, int index ) =>
		new( group, $"group-{index + 1}", "Prices don’t include sales tax", BodyFirst: false, ShowPhotos: false, Mist: index % 2 == 1, First: index == 0 );
}
