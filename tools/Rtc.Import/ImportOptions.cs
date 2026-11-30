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
	/// <summary>Terry's event flyers, for What's New items that promote an event.</summary>
	public string FlyersPath { get; set; } = "";
	/// <summary>Stock pro photos (the silhouettes), each added to the Pros media folder.</summary>
	public string ProPhotosPath { get; set; } = "";
	/// <summary>The approved court availability prototype, whose <c>memberData</c> block holds the made-up members; read only with <see cref="SampleData"/> on.</summary>
	public string MembersPath { get; set; } = "";
	/// <summary>Seeds the made-up members and two weeks of bookings for them; off for the production import.</summary>
	public bool SampleData { get; set; }
}
