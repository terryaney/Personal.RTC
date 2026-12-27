using System.ComponentModel.DataAnnotations;

namespace Rtc.Web.Data;

/// <summary>One row of work a staff person logged. Once processed, only accounting changes it.</summary>
public abstract class StaffLogEntry
{
	public int Id { get; set; }

	/// <summary>The sign-in email that logged it; the pro's slug for a private lesson whose pro has no staff entry.</summary>
	public string StaffEmail { get; set; } = "";

	/// <summary>The name when it was logged.</summary>
	public string StaffName { get; set; } = "";
	public DateOnly Date { get; set; }

	/// <summary>Null until accounting processes the row.</summary>
	[ConcurrencyCheck]
	public DateTime? ProcessedAt { get; set; }
	public string? ProcessedBy { get; set; }
	public DateTime CreatedAt { get; set; }
	public DateTime? UpdatedAt { get; set; }
	public string? UpdatedBy { get; set; }
}