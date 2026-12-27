namespace Rtc.Web.Data;

public class StringingEntry : StaffLogEntry
{
	/// <summary>Null when the player was typed.</summary>
	public int? MemberId { get; set; }
	public Member? Member { get; set; }
	public string PlayerName { get; set; } = "";
	public string Racquet { get; set; } = "";
	public string String1 { get; set; } = "";

	/// <summary>The second string of a hybrid; null for one string.</summary>
	public string? String2 { get; set; }

	/// <summary>Pounds, to one decimal.</summary>
	public decimal Tension1 { get; set; }

	/// <summary>Pounds, to one decimal; null when a hybrid's second string takes <see cref="Tension1"/>.</summary>
	public decimal? Tension2 { get; set; }
	public string? Note { get; set; }
}