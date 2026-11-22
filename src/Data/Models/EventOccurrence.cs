namespace Rtc.Web.Data;

public class EventOccurrence
{
	public int Id { get; set; }
	public int EventId { get; set; }
	public Event Event { get; set; } = null!;
	public DateOnly? FirstDate { get; set; }
	public DateOnly? LastDate { get; set; }
	public int? EntryFormDocumentId { get; set; }
	public Document? EntryFormDocument { get; set; }
	public DateOnly? EntryDeadline { get; set; }
	public string? CostText { get; set; }
	public string? Body { get; set; }
	/// <summary>The optional thumbnail, a media path.</summary>
	public string? ImagePath { get; set; }
	public bool IsDeleted { get; set; }
}
