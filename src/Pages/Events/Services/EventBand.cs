using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.Events;

/// <summary>An event page's navy band (<c>Shared/Public/_EventBand</c>): title, Who, the details between white court lines with the date flag, and the photo.</summary>
/// <param name="Photo">Null draws the court.</param>
/// <param name="AddPhotos">The occurrence running today, which staff can add photos to; null otherwise.</param>
public sealed record EventBand(
	IReadOnlyList<PageHead.Crumb> Crumbs, string Title, string? Who, IReadOnlyList<EventBand.Fact> Facts, EventWhen.Flag Flag,
	PhotoViewer.Photo? Photo, bool IsIndoor, EventTheme Theme, string Slug, int Year, AddPhotosButton? AddPhotos = null )
{
	/// <param name="Href">App-relative link on the value; null for text.</param>
	/// <param name="Note">A smaller line under the value.</param>
	/// <param name="IsWide">Spans both columns, for a long cost.</param>
	/// <param name="IsMuted">"Entries closed Jun 17".</param>
	/// <param name="NewTab">A PDF, opened in a new tab.</param>
	public sealed record Fact( string Label, string Value, string? Href = null, string? Note = null, bool IsWide = false, bool IsMuted = false, bool NewTab = false );

	public const int WideCost = 30;

	/// <summary>The event's own page: Where, Cost, Enter By and the Entry Form, with the lead photo.</summary>
	public static EventBand ForEvent( EventList.Dated date, DateOnly today )
	{
		var occurrence = date.Occurrence;
		var facts = new List<Fact>();

		if ( Where( date.Event ) is { } where ) facts.Add( where );

		if ( occurrence.CostText is { } cost )
		{
			facts.Add( new Fact( "Cost", cost, IsWide: cost.Length > WideCost ) );
		}

		if ( occurrence.EntryDeadline is { } deadline )
		{
			facts.Add( EventWhen.EntriesClosed( occurrence, today )
				? new Fact( "Enter By", $"Entries closed {deadline:MMM d}", IsMuted: true )
				: new Fact( "Enter By", $"{deadline:dddd, MMM d}" ) );
		}

		if ( occurrence.EntryFormDocument is { } form )
		{
			facts.Add( new Fact( "Entry Form", "Entry Form (PDF)", $"~/documents/{form.FileName}", NewTab: true ) );
		}

		return new EventBand(
			[ new( "Home", "~/" ), new( "Events", "~/events" ), new( date.Title ) ],
			date.Title, date.Who, facts, EventWhen.FlagFor( date, withYear: true ), date.Lead, date.IsIndoor, date.Event.Theme, date.Event.Slug, date.Year,
			date.Status == EventList.Status.Now ? new AddPhotosButton( occurrence.EventId, occurrence.Id ) : null
		);
	}

	/// <summary>An earlier year's page: Where, and View This Year's Event when the event has a date this year.</summary>
	/// <param name="thisYear">The event's latest date when it falls in this year; null otherwise.</param>
	/// <param name="photo">A random photo of that year; null draws the court.</param>
	public static EventBand ForYear( EventList.Dated date, EventList.Dated? thisYear, PhotoViewer.Photo? photo )
	{
		var facts = new List<Fact>();

		if ( Where( date.Event ) is { } where ) facts.Add( where );

		if ( thisYear is not null )
		{
			facts.Add( new Fact( "This Year", "View This Year's Event", thisYear.Path, Admin.Events.EventDates.Text( thisYear.First, thisYear.Last ) ) );
		}

		return new EventBand(
			[ new( "Home", "~/" ), new( "Events", "~/events" ), new( date.Event.Title, $"~/events/{date.Event.Slug}" ), new( $"{date.Year}" ) ],
			date.Title, date.Who, facts, EventWhen.FlagFor( date, withYear: true ), photo, date.IsIndoor, date.Event.Theme, date.Event.Slug, date.Year
		);
	}

	/// <returns>The site with its address's first line, else the other location; null with neither.</returns>
	private static Fact? Where( Event linked ) =>
		linked.Site is { } site
			? new Fact( "Where", site.Name, $"~/{site.Code}", PublicLayout.Info( site ).AddressLines.FirstOrDefault() )
			: linked.LocationText is { } location ? new Fact( "Where", location )
			: null;
}
