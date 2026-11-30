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
	public string? ProgramName { get; set; }
	public string? Instructor { get; set; }
	public string? Notes { get; set; }
	public required string CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
}
