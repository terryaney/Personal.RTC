namespace Rtc.Web.Infrastructure;

public sealed class RtcOptions
{
	public const string SectionName = "Rtc";

	/// <summary>Folder holding rtc.db, media/ and logs/; kept outside the deploy folder.</summary>
	public string DataPath { get; set; } = "";
}
