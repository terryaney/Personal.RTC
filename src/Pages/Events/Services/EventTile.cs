using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.Events;

/// <summary>A date's photo tile (<c>Shared/Public/_EventTiles</c>): the date on the optic flag, the site tag, title, Who, a past date's Closing Summary, then one line.</summary>
/// <param name="SiteTag">"Indoor", "Outdoor"; null when the event isn't at a site.</param>
/// <param name="Summary">The Closing Summary as plain text, cut to three lines by CSS; empty with none.</param>
/// <param name="Line">"Enter by Jun 17", "In 9 days" or "4 photos"; null with nothing to say.</param>
/// <param name="LineIsSoon">Sets <paramref name="Line"/> in optic yellow.</param>
public sealed record EventTile(
	string Path, string Title, string? Who, string? SiteTag, bool IsIndoor, EventWhen.Flag Flag,
	PhotoViewer.Photo? Photo, string Summary, string? Line, bool LineIsSoon )
{
	public static EventTile For( EventList.Dated date, DateOnly today )
	{
		var occurrence = date.Occurrence;
		var soon = EventWhen.Soon( date, today );
		var line = date.IsPast ? Photos( date.Photos.Count, "No photos yet" )
			: occurrence.EntryDeadline is { } deadline && !EventWhen.EntriesClosed( occurrence, today ) ? $"Enter by {deadline:MMM d}"
			: soon;

		return new EventTile(
			date.Path, date.Event.Title, date.Event.Who, date.Event.Site is { } site ? PublicLayout.ShortName( site ) : null, date.IsIndoor,
			EventWhen.FlagFor( date ), date.Lead, date.Summary, line, !date.IsPast && line == soon && soon is not null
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
