namespace Rtc.Web.Data;

public class PriceItem
{
	public int Id { get; set; }
	public int SiteId { get; set; }
	public Site Site { get; set; } = null!;
	public required string Group { get; set; }
	public required string Label { get; set; }
	/// <summary>Null for a text-only line.</summary>
	public int? PriceCents { get; set; }
	public string? Note { get; set; }
	public int Sort { get; set; }
}
