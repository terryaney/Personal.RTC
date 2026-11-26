namespace Rtc.Web.Data;

/// <summary>What stays the same each time an event happens; its dates and details are its <see cref="Occurrences"/>.</summary>
public class Event
{
	public int Id { get; set; }
	public required string Title { get; set; }
	/// <summary>The public page's URL segment (<c>/events/{slug}</c>); set when added, never changed, unique among every event, deleted ones too.</summary>
	public required string Slug { get; set; }
	/// <summary>Set when the event is added and never changed; a one-time event has exactly one occurrence.</summary>
	public bool IsRecurring { get; set; }
	public string? Who { get; set; }
	public int? SiteId { get; set; }
	public Site? Site { get; set; }
	public string? LocationText { get; set; }
	/// <summary>Deleting flags only the event: its occurrences keep their own flag and leave with it.</summary>
	public bool IsDeleted { get; set; }
	public List<EventOccurrence> Occurrences { get; set; } = [];
}
