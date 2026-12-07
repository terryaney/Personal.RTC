namespace Rtc.Web.Data;

public class Member
{
	public int Id { get; set; }
	public required string FirstName { get; set; }
	public required string LastName { get; set; }
	/// <summary>Where booking emails go; null sends none.</summary>
	public string? Email { get; set; }
	public string? Phone { get; set; }
	/// <summary>"Display My Name on Reservations": the public schedule shows this member's name; never for a guest.</summary>
	public bool DisplayMyName { get; set; }
	/// <summary>Club time; the earliest a person is known, not when they joined a site.</summary>
	public DateTime CreatedAt { get; set; }
	public int? MergedIntoMemberId { get; set; }
	public Member? MergedIntoMember { get; set; }
	public List<Membership> Memberships { get; set; } = [];
}
