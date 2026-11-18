namespace Rtc.Web.Data;

public class Court
{
	public int Id { get; set; }
	public int SiteId { get; set; }
	public Site Site { get; set; } = null!;
	public int Number { get; set; }
	public required string Name { get; set; }
	public bool Active { get; set; }
}
