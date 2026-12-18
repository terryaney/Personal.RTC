using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.Events;

/// <summary>What <c>Shared/Public/_EventPage</c> shows for one date: on the site and in the admin's live preview.</summary>
/// <param name="IsYearPage">An earlier year's page: no event text and no More Events.</param>
/// <param name="TextHtml">The event page's text, when no Closing Summary replaces it; empty on a year's page.</param>
/// <param name="Years">Null when the event has no earlier date.</param>
/// <param name="More">Other events' dates, Coming Up's then Earlier This Year's; empty on a year's page.</param>
public sealed record EventPage(
	EventList.Dated Date, bool IsYearPage, EventBand Band, string TextHtml, string PhotosTitle,
	IReadOnlyList<PhotoViewer.Shot> Shots, PreviousYears? Years, IReadOnlyList<EventTile> More, PhotoViewer Viewer )
{
	public const int MoreEvents = 3;

	/// <summary>The page for <paramref name="date"/>: the event's own when it's the latest, else its year's.</summary>
	/// <param name="all">Every date (<see cref="EventList.LoadAsync"/>), <paramref name="date"/> among them.</param>
	public static EventPage For( IReadOnlyList<EventList.Dated> all, EventList.Dated date, SiteValuesCache.Snapshot values, string pathBase, DateOnly today )
	{
		var dates = all.Where( d => d.Event.Id == date.Event.Id ).ToList();
		var latest = dates.Single( d => d.IsLatest );
		var earlier = dates.Where( d => !d.IsLatest ).OrderByDescending( d => d.First ).ToList();
		var random = Random.Shared;

		if ( !date.IsLatest )
		{
			var band = EventBand.ForYear( date, latest.Year == today.Year ? latest : null, date.Photos.Count == 0 ? null : date.Photos[ random.Next( date.Photos.Count ) ] );
			return Build( date, true, band, "", "Event Photos", PreviousYears.For( earlier, date, random ), [] );
		}

		var text = date.SummaryHtml != "" ? "" : StaffText.Render( date.Occurrence.Body, values.Texts( date.Event.Site?.Code ), false, pathBase ).Html;
		List<EventTile> more =
		[
			.. EventList.ComingUp( all ).Concat( EventList.PastIn( all, today.Year ) )
				.Where( d => d.Event.Id != date.Event.Id )
				.Take( MoreEvents )
				.Select( d => EventTile.For( d, today ) )
		];

		return Build(
			date, false, EventBand.ForEvent( date, today ), text, date.Year == today.Year ? "This Year’s Photos" : "Event Photos",
			earlier.Count == 0 ? null : PreviousYears.For( earlier, null, random ), more
		);
	}

	private static EventPage Build( EventList.Dated date, bool isYearPage, EventBand band, string text, string photosTitle, PreviousYears? years, IReadOnlyList<EventTile> more ) => new(
		date, isYearPage, band, text, photosTitle,
		[ .. date.Photos.Select( ( p, i ) => new PhotoViewer.Shot( date.GalleryKey, i, date.Photos.Count, p ) ) ],
		years, more, new( date.Photos.Count == 0 ? [] : [ date.Gallery ] )
	);
}
