namespace Rtc.Web.Data;

public class Member
{
	public int Id { get; set; }
	public required string FirstName { get; set; }
	public required string LastName { get; set; }
	/// <summary>Where booking emails go and the member's sign-in; null sends none and can't sign in.</summary>
	public string? Email { get; set; }
	public string? Phone { get; set; }
	/// <summary>Online cancels less than 24 hours before the start and an hour or more after booking: 1 for the member who made it, or 0.5 each to that member and the player who cancels it.</summary>
	public decimal CanceledReservations { get; set; }
	/// <summary>Drop-in classes the member joined online and left online less than 24 hours before the start, an hour or more after joining.</summary>
	public int CanceledDropIns { get; set; }
	/// <summary>Club time; the earliest a person is known, not when they joined a site.</summary>
	public DateTime CreatedAt { get; set; }
	public int? MergedIntoMemberId { get; set; }
	public Member? MergedIntoMember { get; set; }
	public List<Membership> Memberships { get; set; } = [];
}
