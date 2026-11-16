namespace Rtc.Web.Data;

public class PageText
{
	public int Id { get; set; }
	public required string Page { get; set; }
	public required string BlockKey { get; set; }
	public required string Body { get; set; }
}
