using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.Events;

/// <summary>An event's earlier dates as What's New's grid (<c>Shared/Public/_EventYears</c>), one box per date.</summary>
/// <param name="FillLarge">Blank cells that finish the last row three across, so its row rule runs under every column.</param>
/// <param name="FillMedium">The same, two across.</param>
public sealed record PreviousYears( IReadOnlyList<PreviousYears.Box> Boxes, int FillLarge, int FillMedium )
{
	/// <param name="Title">"Jun 20-22, 2025".</param>
	/// <param name="Photo">A random photo of that date; null draws the court.</param>
	/// <param name="Summary">The Closing Summary as plain text, cut to four lines; empty shows <paramref name="Count"/>.</param>
	/// <param name="Count">"6 photos", "No photos".</param>
	/// <param name="IsShown">The date whose page this is: dimmed under "Showing", not a link.</param>
	public sealed record Box( string Path, string Title, PhotoViewer.Photo? Photo, bool IsIndoor, string Summary, string Count, bool IsShown );

	/// <param name="earlier">Every date but the event's latest, latest first.</param>
	/// <param name="shown">The earlier date whose page this is; null on the event's own page.</param>
	public static PreviousYears For( IReadOnlyList<EventList.Dated> earlier, EventList.Dated? shown, Random random )
	{
		var n = earlier.Count;

		return new PreviousYears(
			[ .. earlier.Select( d => new Box(
				d.Path, Admin.Events.EventDates.Text( d.First, d.Last ),
				d.Photos.Count == 0 ? null : d.Photos[ random.Next( d.Photos.Count ) ],
				d.IsIndoor, d.Summary, EventTile.Photos( d.Photos.Count, "No photos" ), ReferenceEquals( d, shown ) ) ) ],
			n > 3 ? ( 3 - n % 3 ) % 3 : 0,
			n > 2 ? ( 2 - n % 2 ) % 2 : 0
		);
	}
}
