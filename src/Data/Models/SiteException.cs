namespace Rtc.Web.Data;

public enum SiteExceptionKind { Closed, Special, Extra }

public class SiteException
{
	public int Id { get; set; }
	public int SiteId { get; set; }
	public Site Site { get; set; } = null!;
	public DateOnly FirstDate { get; set; }
	public DateOnly LastDate { get; set; }
	public SiteExceptionKind Kind { get; set; }
	/// <summary>Null with <see cref="Closes"/> null means the whole day.</summary>
	public TimeOnly? Opens { get; set; }
	public TimeOnly? Closes { get; set; }
	public string? Reason { get; set; }
	/// <summary>Made by Close Now on the staff courts page; Reopen removes it.</summary>
	public bool IsCloseNow { get; set; }
	public bool IsDeleted { get; set; }
}
