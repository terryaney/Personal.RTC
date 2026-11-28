namespace Rtc.Web.Data;

/// <summary>How a What's New card shows its images: cropped under the title, or the first whole with no label or title, opening the photo viewer or, for an event promotion, the event's page.</summary>
public enum UpdateImageStyle { Thumbnail, Flyer, FlyerLink }

public class Update
{
	public int Id { get; set; }
	public required string Title { get; set; }
	public string? Label { get; set; }
	public string? Body { get; set; }
	public UpdateImageStyle ImageShownAs { get; set; }
	/// <summary>Where a Thumbnail's 3:2 crop sits on its first image, in percent from the top (0 the top, 50 the middle).</summary>
	public int ImageFocus { get; set; } = 50;
	/// <summary>How much of a Flyer shows before its bottom fades, in percent of its height (100 shows it whole); null lines it up with its row's other flyers.</summary>
	public int? FlyerShowPercent { get; set; }
	/// <summary>Its images, in Sort order; inactive ones were removed.</summary>
	public List<Photo> Photos { get; set; } = [];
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
