namespace Rtc.Web.Data;

public class SeasonHours
{
	public int Id { get; set; }
	public int SeasonId { get; set; }
	public SiteSeason Season { get; set; } = null!;
	public DayOfWeek Weekday { get; set; }
	public TimeOnly Opens { get; set; }
	public TimeOnly Closes { get; set; }
}
