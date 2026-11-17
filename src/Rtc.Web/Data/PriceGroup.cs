namespace Rtc.Web.Data;

public class PriceGroup
{
	public int Id { get; set; }
	public int SiteId { get; set; }
	public Site Site { get; set; } = null!;
	public required string Name { get; set; }
	/// <summary>Optional short name for value tokens in staff text; unique within the site when set.</summary>
	public string? Key { get; set; }
	/// <summary>The service whose page shows this group; null for a group on the Pro Shop page.</summary>
	public int? ServiceId { get; set; }
	public Service? Service { get; set; }
	public int Sort { get; set; }
}
