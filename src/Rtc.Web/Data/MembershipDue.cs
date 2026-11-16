namespace Rtc.Web.Data;

public enum MembershipPeriod { Month, Season }

public class MembershipDue
{
	public int Id { get; set; }
	public int SiteId { get; set; }
	public Site Site { get; set; } = null!;
	public required string Label { get; set; }
	public int PriceCents { get; set; }
	public MembershipPeriod Period { get; set; }
	public int Sort { get; set; }
}
