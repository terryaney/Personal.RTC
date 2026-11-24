namespace Rtc.Web.Data;

public class Document
{
	public int Id { get; set; }
	/// <summary>The name in the public <c>/documents/{FileName}</c> URL; set when added and never changed.</summary>
	public required string FileName { get; set; }
	public required string Title { get; set; }
	/// <summary>The current file, relative to <c>DataPath</c>, e.g. <c>media/documents/Indoor_Brochure.pdf</c>.</summary>
	public required string FilePath { get; set; }
	public long Bytes { get; set; }
	/// <summary>Hidden from the admin list and pickers, its files kept on disk; History can restore it.</summary>
	public bool IsDeleted { get; set; }
}
