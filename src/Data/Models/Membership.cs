namespace Rtc.Web.Data;

public class Membership
{
	public const string GuestLabel = "Non-Member / Guest";

	public int Id { get; set; }
	public int MemberId { get; set; }
	public Member Member { get; set; } = null!;
	public int SiteId { get; set; }
	public Site Site { get; set; } = null!;
	public int MembershipDueId { get; set; }
	public MembershipDue MembershipDue { get; set; } = null!;
	public bool NoCharge { get; set; }
	public bool IsPrimary { get; set; }
	public int? PrimaryMemberId { get; set; }
	public Member? PrimaryMember { get; set; }
	/// <summary>Club time.</summary>
	public DateTime CreatedAt { get; set; }
	public DateTime UpdatedAt { get; set; }
}
