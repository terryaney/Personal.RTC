namespace Rtc.Web.Data;

public class Member
{
	public int Id { get; set; }
	public required string FirstName { get; set; }
	public required string LastName { get; set; }
	/// <summary>Where booking emails go and the member's sign-in; null sends none and can't sign in.</summary>
	public string? Email { get; set; }
	public string? Phone { get; set; }
	/// <summary>Reservations and drop-in visits the member cancelled an hour or more after making them.</summary>
	public int CanceledReservations { get; set; }
	/// <summary>Club time; the earliest a person is known, not when they joined a site.</summary>
	public DateTime CreatedAt { get; set; }
	public int? MergedIntoMemberId { get; set; }
	public Member? MergedIntoMember { get; set; }
	public List<Membership> Memberships { get; set; } = [];
}
