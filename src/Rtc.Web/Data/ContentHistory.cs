namespace Rtc.Web.Data;

public enum HistoryAction { Modified, Restored, Added, Deleted }

public class ContentHistory
{
	public int Id { get; set; }
	public required string TableName { get; set; }
	public int RowId { get; set; }
	/// <summary>The site the row belongs to, so a parent page's history can include its child rows; null for club-wide rows.</summary>
	public int? SiteId { get; set; }
	/// <summary>The admin page the save was made on, e.g. "Site Details".</summary>
	public required string PageTitle { get; set; }
	/// <summary>The child row's name when it was saved, e.g. a rate's name; null for the page's own row.</summary>
	public string? ItemName { get; set; }
	public HistoryAction Action { get; set; }
	/// <summary>The fields the save changed, as they were before it (JSON object by property name); empty for an add.</summary>
	public required string BeforeJson { get; set; }
	/// <summary>The same fields as the save left them.</summary>
	public required string AfterJson { get; set; }
	public required string ChangedBy { get; set; }
	public DateTime ChangedAt { get; set; }
}
