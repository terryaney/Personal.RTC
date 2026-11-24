namespace Rtc.Web.Data;

public class PriceGroup
{
	public const string PrivatesCode = "privates";
	public const string PartiesCode = "parties";
	public const string BirthdaysCode = "birthdays";

	public int Id { get; set; }
	public int SiteId { get; set; }
	public Site Site { get; set; } = null!;
	public required string Name { get; set; }
	/// <summary>Optional short name for value tokens in staff text; unique among the site's groups that aren't deleted.</summary>
	public string? Key { get; set; }
	/// <summary>A built-in service group's fixed code (<see cref="PrivatesCode"/>, …), which its public page finds it by; null for a staff group. A group with a code can't be deleted.</summary>
	public string? Code { get; set; }
	/// <summary>Markdown staff text shown on a built-in group's public page; null for a staff group.</summary>
	public string? Body { get; set; }
	/// <summary>Hidden from the admin list and public pages along with its items, which keep their own flag; History can restore it.</summary>
	public bool IsDeleted { get; set; }
	public int Sort { get; set; }
}
