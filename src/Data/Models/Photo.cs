namespace Rtc.Web.Data;

public enum PhotoList { Home, Hero, SitePage, Shop, Service, Update }

public class Photo
{
	public int Id { get; set; }
	public int MediaFileId { get; set; }
	public MediaFile MediaFile { get; set; } = null!;
	public PhotoList List { get; set; }
	/// <summary>The site whose Hero, SitePage or Shop list holds the photo; null for Home and Service.</summary>
	public int? SiteId { get; set; }
	public Site? Site { get; set; }
	/// <summary>The built-in service group whose Service list holds the photo; null for every other list.</summary>
	public int? PriceGroupId { get; set; }
	public PriceGroup? PriceGroup { get; set; }
	/// <summary>The What's New update whose Update list holds the photo; null for every other list.</summary>
	public int? UpdateId { get; set; }
	public Update? Update { get; set; }
	public int Sort { get; set; }
	/// <summary>False hides the photo from its list and keeps the row, so History can restore it and adding the image again brings it back.</summary>
	public bool Active { get; set; }
}
