namespace Rtc.Web.Data;

public class Event
{
	public int Id { get; set; }
	public required string Title { get; set; }
	public int? SeriesId { get; set; }
	public EventSeries? Series { get; set; }
	public string? Who { get; set; }
	public DateOnly? FirstDate { get; set; }
	public DateOnly? LastDate { get; set; }
	public int? SiteId { get; set; }
	public Site? Site { get; set; }
	public string? LocationText { get; set; }
	public int? EntryFormDocumentId { get; set; }
	public Document? EntryFormDocument { get; set; }
	public DateOnly? EntryDeadline { get; set; }
	public string? CostText { get; set; }
	public string? Body { get; set; }
}
