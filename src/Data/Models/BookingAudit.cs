namespace Rtc.Web.Data;

public enum BookingAuditAction { Deleted, ChargeReduced }

/// <summary>A deleted booking or a lowered charge, as text. No foreign keys: the row outlives the booking, series and rates it describes.</summary>
public class BookingAudit
{
	public int Id { get; set; }
	public int SiteId { get; set; }
	public BookingAuditAction Action { get; set; }
	/// <summary>Deleted by a closure: a Closed booking over it, or Cancel All outside open hours.</summary>
	public bool ByClosure { get; set; }
	/// <summary>Club time.</summary>
	public DateTime ActionAt { get; set; }
	/// <summary>"Pat Quinlan (pat@example.com)": the staff member, as text.</summary>
	public required string Account { get; set; }
	/// <summary>The delete confirm's reason, or the closure's name; null for none.</summary>
	public string? Reason { get; set; }
	/// <summary>The booking's date; a series delete's first date.</summary>
	public DateOnly Date { get; set; }
	/// <summary>A series delete's last date; null otherwise.</summary>
	public DateOnly? ThroughDate { get; set; }
	public TimeOnly Start { get; set; }
	public TimeOnly End { get; set; }
	/// <summary>"3, 4".</summary>
	public required string Courts { get; set; }
	/// <summary>As the Bookings CSV's Type column.</summary>
	public required string Type { get; set; }
	/// <summary>As the Bookings CSV's Group / Program / Instructor column.</summary>
	public string? GroupProgramInstructor { get; set; }
	public required string Details { get; set; }
}
