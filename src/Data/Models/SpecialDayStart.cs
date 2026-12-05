namespace Rtc.Web.Data;

public class SpecialDayStart
{
	public int Id { get; set; }
	public int SiteProgramId { get; set; }
	public SiteProgram SiteProgram { get; set; } = null!;
	public required string SpecialKey { get; set; }
	public required string LevelKey { get; set; }
	public DateOnly StartsOn { get; set; }
}
