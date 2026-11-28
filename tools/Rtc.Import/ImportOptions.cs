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
}
