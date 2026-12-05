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
	/// <summary>A Class / Program booking's program when one was picked; null for an event or a typed name.</summary>
	public int? SiteProgramId { get; set; }
	public SiteProgram? SiteProgram { get; set; }
	/// <summary>The picked program's level (<see cref="ProgramLevel.Key"/>); null for the program alone.</summary>
	public string? ProgramLevelKey { get; set; }
	/// <summary>The picked program's schedule (<see cref="Data.ProgramSchedule.Key"/>) when it has several; null otherwise.</summary>
	public string? ProgramScheduleKey { get; set; }
	/// <summary>The picked special day (<see cref="HoursRow.Key"/>); null for a regular class.</summary>
	public string? ProgramSpecialKey { get; set; }
	/// <summary>A Class / Program booking for a club event; null otherwise.</summary>
	public int? EventId { get; set; }
	public Event? Event { get; set; }
	/// <summary>The program's or event's name as saved, or a typed name; shown when there's no link, or its level was deleted.</summary>
	public string? ProgramName { get; set; }
	/// <summary>The schedule's name as saved; staff screens only.</summary>
	public string? ProgramSchedule { get; set; }
	/// <summary>The level's name as saved.</summary>
	public string? ProgramLevel { get; set; }
	/// <summary>The special day's label as saved.</summary>
	public string? ProgramSpecial { get; set; }
	/// <summary>A Class / Program booking's public line under its name, e.g. "QS1 4:00-4:45 · QS2 4:45-5:30"; null for none.</summary>
	public string? CourtDisplay { get; set; }
	public string? Instructor { get; set; }
	/// <summary>A Closed court's reason, shown publicly under "Closed"; null for none.</summary>
	public string? Reason { get; set; }
	/// <summary>A Reservation uses a ball machine (billing and the season's machine count).</summary>
	public bool BallMachine { get; set; }
	public int? BallMachineFeeCents { get; set; }
	public PaymentMethod? BallMachinePaidBy { get; set; }
	public int MachineCharge( int? siteFeeCents ) =>
		Type == BookingType.Reservation && BallMachine && Players.Count > 0 && Players.All( p => !p.IsMember )
			? BallMachineFeeCents ?? siteFeeCents ?? 0 : 0;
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
