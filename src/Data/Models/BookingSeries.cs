namespace Rtc.Web.Data;

public enum RepeatFrequency { Weekly, Monthly }

/// <summary>A repeat's rule; each date is its own <see cref="Booking"/> row pointing back here.</summary>
public class BookingSeries
{
	public int Id { get; set; }
	public int SiteId { get; set; }
	public Site Site { get; set; } = null!;
	public RateDays Weekdays { get; set; }
	public RepeatFrequency Frequency { get; set; }
	/// <summary>Weeks or months between dates: 1 for every week or month.</summary>
	public int Interval { get; set; } = 1;
	/// <summary>Monthly only: 1-4 for the first to fourth of <see cref="Weekdays"/> in the month, -1 for the last; null for <see cref="FirstDate"/>'s day number every month.</summary>
	public int? WeekOfMonth { get; set; }
	public TimeOnly Start { get; set; }
	public TimeOnly End { get; set; }
	public DateOnly FirstDate { get; set; }
	public DateOnly LastDate { get; set; }
	public BookingType Type { get; set; }
	public int? PctGroupId { get; set; }
	public PctGroup? PctGroup { get; set; }
	public int? SiteProgramId { get; set; }
	public SiteProgram? SiteProgram { get; set; }
	public string? ProgramLevelKey { get; set; }
	public string? ProgramScheduleKey { get; set; }
	public string? ProgramSpecialKey { get; set; }
	public int? EventId { get; set; }
	public Event? Event { get; set; }
	public string? ProgramName { get; set; }
	public string? ProgramSchedule { get; set; }
	public string? ProgramLevel { get; set; }
	public string? ProgramSpecial { get; set; }
	public string? CourtDisplay { get; set; }
	public string? Instructor { get; set; }
	public string? Notes { get; set; }
	public required string CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
}
