namespace Rtc.Web.Infrastructure;

public sealed class RtcOptions
{
	public const string SectionName = "Rtc";

	/// <summary>Folder holding rtc.db, media/ and logs/; kept outside the deploy folder.</summary>
	public string DataPath { get; set; } = "";

	/// <summary>Everyone who can sign in; reloaded when appsettings changes.</summary>
	public List<StaffMember> Staff { get; set; } = [];
}

public enum StaffRole { Staff, Admin }

public sealed class StaffMember
{
	public string Email { get; set; } = "";
	public string Name { get; set; } = "";
	public StaffRole Role { get; set; }
}
