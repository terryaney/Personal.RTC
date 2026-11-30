namespace Rtc.Web.Data;

public enum BookingType { Reservation, Pct, Program, PrivateLesson, Closed }

public class Booking
{
	public int Id { get; set; }
	public int SiteId { get; set; }
	public Site Site { get; set; } = null!;
	public int? SeriesId { get; set; }
	public BookingSeries? Series { get; set; }
	public DateOnly Date { get; set; }
	public TimeOnly Start { get; set; }
	public TimeOnly End { get; set; }
	public BookingType Type { get; set; }
	/// <summary>A PCT booking's group; null is No Group.</summary>
	public int? PctGroupId { get; set; }
	public PctGroup? PctGroup { get; set; }
	/// <summary>A Class / Program booking's program, as picked or typed.</summary>
	public string? ProgramName { get; set; }
	public string? Instructor { get; set; }
	/// <summary>A Closed court's reason, shown publicly under "Closed"; null for none.</summary>
	public string? Reason { get; set; }
	/// <summary>A Reservation uses a ball machine (billing and the season's machine count).</summary>
	public bool BallMachine { get; set; }
	/// <summary>An outdoor class or lesson moved inside for rain on this date; its courts count as free.</summary>
	public bool MovedInside { get; set; }
	public string? MovedInsideBy { get; set; }
	public DateTime? MovedInsideAt { get; set; }
	/// <summary>On the indoor booking made for a rained-out one: that outdoor booking.</summary>
	public int? RainFromBookingId { get; set; }
	public Booking? RainFromBooking { get; set; }
	/// <summary>A series date changed on its own; regenerating the series leaves it.</summary>
	public bool IsException { get; set; }
	/// <summary>Desk Notes, staff only.</summary>
	public string? Notes { get; set; }
	public required string CreatedBy { get; set; }
	public DateTime CreatedAt { get; set; }
	public string? UpdatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }
	/// <summary>Club time of the soft delete; a cancelled booking frees its courts.</summary>
	public DateTime? CancelledAt { get; set; }
	public List<BookingSegment> Segments { get; set; } = [];
	public List<BookingPlayer> Players { get; set; } = [];
}
