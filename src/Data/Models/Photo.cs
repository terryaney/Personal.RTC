namespace Rtc.Web.Data;

public class Photo
{
	public int Id { get; set; }
	public required string FilePath { get; set; }
	public string? ThumbPath { get; set; }
	public string? Caption { get; set; }
	public DateOnly? TakenOn { get; set; }
	public bool ShowOnHome { get; set; }
	public int? HeroSiteId { get; set; }
	public Site? HeroSite { get; set; }
	public int? SiteId { get; set; }
	public Site? Site { get; set; }
	public int? EventOccurrenceId { get; set; }
	public EventOccurrence? EventOccurrence { get; set; }
	/// <summary>A built-in service group whose page shows the photo, in <see cref="Sort"/> order.</summary>
	public int? PriceGroupId { get; set; }
	public PriceGroup? PriceGroup { get; set; }
	public int Sort { get; set; }
	/// <summary>False hides the photo from its placement; a removed service photo keeps its group so History can restore it.</summary>
	public bool Active { get; set; }
}
