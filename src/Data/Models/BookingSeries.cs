namespace Rtc.Web.Data;

/// <summary>A weekly repeat's rule; each date is its own <see cref="Booking"/> row pointing back here.</summary>
public class BookingSeries
{
	public int Id { get; set; }
	public int SiteId { get; set; }
	public Site Site { get; set; } = null!;
	public RateDays Weekdays { get; set; }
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
	public List<SeriesCourt> PlannedCourts { get; set; } = [];
	public List<DateOnly> SkippedDates { get; set; } = [];
	public required string CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
}

public sealed record SeriesCourt( int Number, TimeOnly Start, TimeOnly End );
