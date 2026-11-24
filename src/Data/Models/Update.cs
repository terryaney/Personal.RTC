namespace Rtc.Web.Data;

public class Update
{
	public int Id { get; set; }
	public required string Title { get; set; }
	public string? Label { get; set; }
	public string? Body { get; set; }
	public int? ImageId { get; set; }
	public MediaFile? Image { get; set; }
	public DateOnly? ShowFrom { get; set; }
	public DateOnly? ShowUntil { get; set; }
	public bool IsFeatured { get; set; }
	public string? FeatureFigure { get; set; }
	public string? FeatureFigureNote { get; set; }
	public bool ShowAsBanner { get; set; }
	public string? BannerText { get; set; }
	public string? BannerLinkText { get; set; }
	public string? BannerLinkUrl { get; set; }
	public int? EventOccurrenceId { get; set; }
	public EventOccurrence? EventOccurrence { get; set; }
	/// <summary>Hidden from the admin list and public pages; History can restore it.</summary>
	public bool IsDeleted { get; set; }
	public int Sort { get; set; }
}
