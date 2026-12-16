namespace Rtc.Web.Data;

/// <summary>Staff-edited wording of one booking email, or the signature every one ends with; one row per <see cref="NotificationKind"/>, seeded by the importer.</summary>
public class Notification
{
	public int Id { get; set; }
	public NotificationKind Kind { get; set; }
	/// <summary>Plain text with value tokens; empty for <see cref="NotificationKind.Signature"/>.</summary>
	public string Subject { get; set; } = "";
	/// <summary>Markdown with value tokens: the paragraph after the greeting, or the signature itself.</summary>
	public string Intro { get; set; } = "";
	/// <summary>Markdown with value tokens after the details table; null for none.</summary>
	public string? Closing { get; set; }
}

public enum NotificationKind
{
	ReservationConfirmed,
	ReservationChanged,
	ReservationCancelled,
	LessonConfirmed,
	LessonChanged,
	LessonCancelled,
	DropInReserved,
	DropInCancelled,
	DropInThanks,
	Signature
}
