namespace Rtc.Web.Data;

public class Pro
{
	public int Id { get; set; }
	/// <summary>The public page's URL segment (<c>/pros/{slug}</c>); set when the pro is added and never changed.</summary>
	public required string Slug { get; set; }
	public required string Name { get; set; }
	public string? Role { get; set; }
	public int? PhotoId { get; set; }
	public MediaFile? Photo { get; set; }
	public string? Birthplace { get; set; }
	public string? Resides { get; set; }
	public string? Education { get; set; }
	/// <summary>The year the pro started at RTC, shown as "Since 2002"; null when not known.</summary>
	public int? StartYear { get; set; }
	public string? Bio { get; set; }
	public int Sort { get; set; }
	/// <summary>Shown on the public site; a new pro starts hidden until staff enable it.</summary>
	public bool Active { get; set; }
	/// <summary>Hidden from the admin list and public pages; History can restore it. Its slug stays taken.</summary>
	public bool IsDeleted { get; set; }
}
