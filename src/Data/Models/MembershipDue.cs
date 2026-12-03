namespace Rtc.Web.Data;

public enum MembershipPeriod { Month, Season }

public class MembershipDue
{
	public int Id { get; set; }
	public int SiteId { get; set; }
	public Site Site { get; set; } = null!;
	public required string Label { get; set; }
	/// <summary>Optional short name for value tokens in staff text; unique within the site's dues that aren't deleted.</summary>
	public string? Key { get; set; }
	public int PriceCents { get; set; }
	public MembershipPeriod Period { get; set; }
	public bool CoversHousehold { get; set; }
	/// <summary>Hidden from the admin list and public pages; History can restore it.</summary>
	public bool IsDeleted { get; set; }
	public int Sort { get; set; }
}
