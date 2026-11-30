using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.Events;

/// <summary>A past date's album (<c>Shared/Public/_EventAlbum</c>): the title to its page, the small date, a featured photo or the court, always four small cells, then the Closing Summary.</summary>
/// <param name="Shots">The featured photo (picked at random on each visit) first, then the others in order; "+N" on the fifth.</param>
/// <param name="SummaryHtml">The rendered Closing Summary; empty with none.</param>
public sealed record EventAlbum( string Id, string Path, string Title, string Days, bool IsIndoor, IReadOnlyList<PhotoViewer.Shot> Shots, string SummaryHtml, EventTheme Theme )
{
	public const int Shown = 5;

	/// <summary>The small cells with no photo, drawn as a camera; with no photos the court takes the featured cell.</summary>
	public int Empty => Shown - Math.Max( Shots.Count, 1 );

	/// <summary>False dims the date in the side list (<c>Shared/Public/_EventList</c>), where it can't be picked.</summary>
	public bool HasContent => Shots.Count > 0 || SummaryHtml != "";

	public static EventAlbum For( EventList.Dated date, Random random )
	{
		var photos = date.Photos;
		var featured = photos.Count == 0 ? 0 : random.Next( photos.Count );
		List<int> order = photos.Count == 0 ? [] : new[] { featured }.Concat( Enumerable.Range( 0, photos.Count ).Where( i => i != featured ) ).Take( Shown ).ToList();
		var more = photos.Count - Shown;

		return new EventAlbum(
			$"{date.Event.Slug}-{date.Year}", date.Path, date.Event.Title, EventWhen.Days( date.First, date.Last ), date.IsIndoor,
			[ .. order.Select( ( index, k ) => new PhotoViewer.Shot( date.GalleryKey, index, photos.Count, photos[ index ], k == Shown - 1 && more > 0 ? more : 0 ) ) ],
			date.SummaryHtml, date.Event.Theme
		);
	}
}
