namespace Rtc.Web.Data;

public class Service
{
	public int Id { get; set; }
	public int SiteId { get; set; }
	public Site Site { get; set; } = null!;
	public required string Code { get; set; }
	public required string Title { get; set; }
	public string? Body { get; set; }
	public int? ListPriceCents { get; set; }
	public string? ListPriceUnit { get; set; }
	public string? ListGroup { get; set; }
	public int Sort { get; set; }
	public bool Active { get; set; }
}
