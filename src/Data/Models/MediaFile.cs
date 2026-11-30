namespace Rtc.Web.Data;

public class MediaFile
{
	public int Id { get; set; }
	public int? FolderId { get; set; }
	public MediaFolder? Folder { get; set; }
	/// <summary>The occurrence whose gallery owns the image; null for an image in a folder.</summary>
	public int? EventOccurrenceId { get; set; }
	public EventOccurrence? EventOccurrence { get; set; }
	public required string FileName { get; set; }
	/// <summary>Relative to <c>DataPath</c>, e.g. <c>media/indoor/Gallery.HomeImage1.jpg</c>.</summary>
	public required string FilePath { get; set; }
	/// <summary>The 600px copy's path; null when there is none.</summary>
	public string? ThumbPath { get; set; }
	public string? Caption { get; set; }
	public DateOnly? TakenOn { get; set; }
	/// <summary>Where a crop sits on the photo, in percent from the top; null keeps each view's own default.</summary>
	public int? Focus { get; set; }
	public int Width { get; set; }
	public int Height { get; set; }
	public long Bytes { get; set; }
	/// <summary>The order in an occurrence's gallery; unused in a folder.</summary>
	public int Sort { get; set; }
	public required string UploadedBy { get; set; }
	public DateTime UploadedAt { get; set; }
	/// <summary>Hidden from the library and pickers, its files kept on disk; History can restore it.</summary>
	public bool IsDeleted { get; set; }
}
