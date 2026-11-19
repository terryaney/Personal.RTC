namespace Rtc.Web.Data;

public class PriceItem
{
	public int Id { get; set; }
	public int PriceGroupId { get; set; }
	public PriceGroup PriceGroup { get; set; } = null!;
	public required string Label { get; set; }
	/// <summary>Optional short name for value tokens in staff text; unique among the group's items that aren't deleted.</summary>
	public string? Key { get; set; }
	/// <summary>Null for a text-only line.</summary>
	public int? PriceCents { get; set; }
	public string? Note { get; set; }
	/// <summary>Hidden from the admin list and public pages; History can restore it.</summary>
	public bool IsDeleted { get; set; }
	public int Sort { get; set; }
}
