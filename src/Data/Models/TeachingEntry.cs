namespace Rtc.Web.Data;

public enum TeachingKind { Class, Party, Private, Other }

/// <summary>Hours taught, with its own copy of what the booking said, so a later booking change leaves it alone.</summary>
public class TeachingEntry : StaffLogEntry
{
	public TeachingKind Kind { get; set; }

	/// <summary>Null for Other, or once the booking is deleted.</summary>
	public int? BookingId { get; set; }
	public Booking? Booking { get; set; }
	public string ClassName { get; set; } = "";
	public string? LevelName { get; set; }

	/// <summary>A party's hosts or a private lesson's students, "Morgan Reed, Taylor Brandt"; null otherwise.</summary>
	public string? Players { get; set; }
	public string? Courts { get; set; }
	public TimeOnly Start { get; set; }
	public int Minutes { get; set; }

	/// <summary>The class's full length; null for Other.</summary>
	public int? ClassMinutes { get; set; }
	public string? Note { get; set; }
}