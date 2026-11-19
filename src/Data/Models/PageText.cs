namespace Rtc.Web.Data;

public class PageText
{
	public int Id { get; set; }
	/// <summary>The site whose page shows the block; null for a club-wide block (home, about).</summary>
	public int? SiteId { get; set; }
	public Site? Site { get; set; }
	public required string Page { get; set; }
	public required string BlockKey { get; set; }
	/// <summary>Markdown with value tokens; empty when the block isn't shown.</summary>
	public required string Body { get; set; }
}
