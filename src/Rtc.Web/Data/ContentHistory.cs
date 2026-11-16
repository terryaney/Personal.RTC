namespace Rtc.Web.Data;

public class ContentHistory
{
	public int Id { get; set; }
	public required string TableName { get; set; }
	public int RowId { get; set; }
	public required string SnapshotJson { get; set; }
	public required string ChangedBy { get; set; }
	public DateTime ChangedAt { get; set; }
}
