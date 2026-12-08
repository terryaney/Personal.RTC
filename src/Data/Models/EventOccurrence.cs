namespace Rtc.Web.Data;

public class EventOccurrence
{
	public int Id { get; set; }
	public int EventId { get; set; }
	public Event Event { get; set; } = null!;
	/// <summary>Replaces the event's title for this date only; null uses the event's. The slug always comes from the event.</summary>
	public string? Title { get; set; }
	/// <summary>Replaces the event's Who for this date only; null uses the event's.</summary>
	public string? Who { get; set; }
	public DateOnly? FirstDate { get; set; }
	public DateOnly? LastDate { get; set; }
	/// <summary>Applies to each day; null with no set time.</summary>
	public TimeOnly? StartTime { get; set; }
	/// <summary>Null with only a start, or no set time; always after <see cref="StartTime"/>.</summary>
	public TimeOnly? EndTime { get; set; }
	public int? EntryFormDocumentId { get; set; }
	public Document? EntryFormDocument { get; set; }
	public DateOnly? EntryDeadline { get; set; }
	public string? CostText { get; set; }
	public string? Body { get; set; }
	/// <summary>Staff markdown written after the event; the public site shows it only once <see cref="LastDate"/> has passed.</summary>
	public string? ClosingSummary { get; set; }
	/// <summary>The optional thumbnail, any library image; the occurrence's gallery is the <see cref="MediaFile"/> rows it owns.</summary>
	public int? ImageId { get; set; }
	public MediaFile? Image { get; set; }
}
