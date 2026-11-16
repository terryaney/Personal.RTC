namespace Rtc.Web.Data;

public class Document
{
	public int Id { get; set; }
	public required string FileName { get; set; }
	public required string Title { get; set; }
	public required string FilePath { get; set; }
}
