namespace Rtc.Web.Data;

/// <summary>Club-wide settings: always exactly one row, seeded by the importer.</summary>
public class ClubSettings
{
	public int Id { get; set; }
	/// <summary>The site whose programs the public site shows first; null is Auto (14 days before a site's Registration Opens).</summary>
	public int? CurrentSeasonSiteId { get; set; }
	public Site? CurrentSeasonSite { get; set; }
}
