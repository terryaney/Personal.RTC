namespace Rtc.Web.Data;

public class SiteSeason
{
	public int Id { get; set; }
	public int SiteId { get; set; }
	public Site Site { get; set; } = null!;
	public required string Name { get; set; }
	public string? Key { get; set; }
	public DateOnly FirstDate { get; set; }
	public DateOnly LastDate { get; set; }
	public int BallMachineCount { get; set; }
	public string? Note { get; set; }
}
