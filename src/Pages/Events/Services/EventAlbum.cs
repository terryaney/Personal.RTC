using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.Events;

/// <summary>A Last Year album (<c>Shared/Public/_EventAlbum</c>): the title to that year's page, the small date, up to five photos, then the Closing Summary.</summary>
/// <param name="Shots">The featured photo (picked at random on each visit) first, then the others in order; "+N" on the fifth.</param>
/// <param name="SummaryHtml">The rendered Closing Summary; empty with none.</param>
public sealed record EventAlbum( string Id, string Path, string Title, string Days, int Year, bool IsIndoor, IReadOnlyList<PhotoViewer.Shot> Shots, string SummaryHtml )
{
	public const int Shown = 5;

	/// <summary>"is-one", "is-2" to "is-4": the mosaic's cells for fewer than five photos, so none is left empty.</summary>
	public string? SizeClass => Shots.Count switch
	{
		1 => "is-one",
		< Shown and > 1 => $"is-{Shots.Count}",
		_ => null
	};

	public static EventAlbum For( EventList.Dated date, Random random )
	{
		var photos = date.Photos;
		var featured = photos.Count == 0 ? 0 : random.Next( photos.Count );
		List<int> order = photos.Count == 0 ? [] : new[] { featured }.Concat( Enumerable.Range( 0, photos.Count ).Where( i => i != featured ) ).Take( Shown ).ToList();
		var more = photos.Count - Shown;

		return new EventAlbum(
			$"{date.Event.Slug}-{date.Year}", date.Path, date.Event.Title, EventWhen.Days( date.First, date.Last ), date.Year, date.IsIndoor,
			[ .. order.Select( ( index, k ) => new PhotoViewer.Shot( date.GalleryKey, index, photos.Count, photos[ index ], k == Shown - 1 && more > 0 ? more : 0 ) ) ],
			date.SummaryHtml
		);
	}
}
