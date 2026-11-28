namespace Rtc.Import;

public sealed class ImportOptions
{
	public const string SectionName = "Import";

	public string SourcePath { get; set; } = "";
	public string DocumentsPath { get; set; } = "";
	public string PagesPath { get; set; } = "";
	public string ImagesPath { get; set; } = "";
	public string EventPhotosPath { get; set; } = "";
	public string WhatsNewPhotosPath { get; set; } = "";
	/// <summary>The approved court availability prototype, whose <c>memberData</c> block seeds <see cref="Member"/>.</summary>
	public string MembersPath { get; set; } = "";
	/// <summary>Seeds two weeks of made-up bookings; off for the production import.</summary>
	public bool SampleBookings { get; set; }
}
