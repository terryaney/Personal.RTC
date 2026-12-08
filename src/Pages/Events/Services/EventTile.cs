using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.Events;

/// <summary>A date's photo tile (<c>Shared/Public/_EventTiles</c>): a date still to come on a tennis ball, a past one on the white flag, the site tag in the photo's corner, then title, its day and times, Who, the text and one line.</summary>
/// <param name="When">"Friday, 7:00-9:00pm" under the title while still to come; null once past or with no set time.</param>
/// <param name="Ball">The date still to come on its tennis ball; null once past, which shows <paramref name="Flag"/>.</param>
/// <param name="SiteTag">"Indoor", "Outdoor"; null when the event isn't at a site.</param>
/// <param name="TextHtml">The event's rendered text while still to come; empty once past or with none.</param>
/// <param name="Summary">A past date's Closing Summary as plain text, cut to three lines by CSS; empty with none.</param>
/// <param name="Soon">"In 9 days", "Tomorrow" or "On now", in optic yellow beside Who; null otherwise.</param>
/// <param name="Line">"Enter by Jun 17", or a past date's "4 photos"; null with nothing to say.</param>
public sealed record EventTile(
	string Path, string Title, string? When, string? Who, string? SiteTag, bool IsIndoor, EventWhen.Flag Flag, EventWhen.Ball? Ball,
	PhotoViewer.Photo? Photo, string TextHtml, string Summary, string? Soon, string? Line, EventTheme Theme, string Slug, int Year )
{
	public static EventTile For( EventList.Dated date, DateOnly today )
	{
		var occurrence = date.Occurrence;
		var flag = EventWhen.FlagFor( date );
		var line = date.IsPast ? Photos( date.Photos.Count, "No photos yet" )
			: occurrence.EntryDeadline is { } deadline && !EventWhen.EntriesClosed( occurrence, today ) ? $"Enter by {deadline:MMM d}"
			: null;

		return new EventTile(
			date.Path, date.Title, !date.IsPast && flag.Times is { } times ? $"{flag.Weekdays}, {times}" : null, date.Who,
			date.Event.Site is { } site ? PublicLayout.ShortName( site ) : null, date.IsIndoor,
			flag, date.IsPast ? null : EventWhen.BallFor( date ), date.Lead,
			date.TextHtml, date.Summary, EventWhen.Soon( date, today ), line, date.Event.Theme, date.Event.Slug, date.Year
		);
	}

	/// <returns>"1 photo", "12 photos", or <paramref name="none"/>.</returns>
	public static string Photos( int count, string none ) => count switch
	{
		0 => none,
		1 => "1 photo",
		_ => $"{count} photos"
	};
}
