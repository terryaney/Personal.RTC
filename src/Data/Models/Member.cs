namespace Rtc.Web.Data;

public class Member
{
	public int Id { get; set; }
	public required string FirstName { get; set; }
	public required string LastName { get; set; }
	/// <summary>Where booking emails go; null sends none.</summary>
	public string? Email { get; set; }
	public string? Phone { get; set; }
	/// <summary>Defaults this player's rate to No Charge on a booking.</summary>
	public bool NoCharge { get; set; }
	/// <summary>"Display My Name on Reservations": the public schedule shows this member's name; never for a guest.</summary>
	public bool DisplayMyName { get; set; }
	/// <summary>Added from a name typed in the booking dialog, not from the club's list.</summary>
	public bool IsGuest { get; set; }
	public bool Active { get; set; }
}
