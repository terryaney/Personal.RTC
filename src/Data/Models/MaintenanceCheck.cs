namespace Rtc.Web.Data;

/// <summary>A ticked item on a site's Seasonal Maintenance checklist; an item with no row isn't done.</summary>
public class MaintenanceCheck
{
	public int Id { get; set; }
	public int SiteId { get; set; }
	public Site Site { get; set; } = null!;
	/// <summary>The checklist item's admin page, e.g. <c>/Admin/BookingDetails/Index</c>.</summary>
	public required string Page { get; set; }
	public required string CheckedBy { get; set; }
	public DateTime CheckedAt { get; set; }
}
