namespace Rtc.Web.Data;

/// <summary>One booking email to one person: written Pending, sent by <see cref="EmailOutbox"/>, kept as Sent or Failed until purged.</summary>
public class OutboxEmail
{
	public int Id { get; set; }
	public int SiteId { get; set; }
	/// <summary>No foreign key: the email outlives a deleted booking.</summary>
	public int BookingId { get; set; }
	public int MemberId { get; set; }
	public NotificationKind Kind { get; set; }
	public string To { get; set; } = "";
	public string? ToName { get; set; }
	public string? Bcc { get; set; }
	public string Subject { get; set; } = "";
	public string Text { get; set; } = "";
	public string Html { get; set; } = "";
	public OutboxStatus Status { get; set; }
	public int Attempts { get; set; }
	/// <summary>When a Pending email is next tried; a send in progress pushes it out so another process skips it.</summary>
	public DateTime NextTry { get; set; }
	public string? LastError { get; set; }
	public DateTime CreatedAt { get; set; }
	public DateTime? SentAt { get; set; }
}

public enum OutboxStatus
{
	Pending,
	Sent,
	Failed
}

/// <summary>A booking change one member hasn't been emailed about yet: the booking as they last heard of it and as it is now, released into <see cref="OutboxEmail"/> rows at <see cref="HoldUntil"/>.</summary>
public class EmailHold
{
	public int Id { get; set; }
	public int SiteId { get; set; }
	/// <summary>No foreign key: a hold outlives a deleted booking, to send its Cancelled.</summary>
	public int BookingId { get; set; }
	public int MemberId { get; set; }
	public EmailFlow Flow { get; set; }
	/// <summary><see cref="Pages.Courts.BookingEmails.Snapshot"/> JSON; null for a booking the member hadn't heard of.</summary>
	public string? Before { get; set; }
	/// <summary><see cref="Pages.Courts.BookingEmails.Snapshot"/> JSON; null once the booking is deleted.</summary>
	public string? After { get; set; }
	/// <summary>The member who made the latest change; null for staff.</summary>
	public string? By { get; set; }
	public string? Reason { get; set; }
	public bool ByClosure { get; set; }
	public string? Bcc { get; set; }
	/// <summary>The site's address for the email's links, from the request that made the latest change.</summary>
	public string Root { get; set; } = "";
	public DateTime ChangedAt { get; set; }
	public DateTime HoldUntil { get; set; }
}

public enum EmailFlow
{
	/// <summary>Reservations and private lessons: Confirmed, Changed, Cancelled.</summary>
	Booking,
	/// <summary>A drop-in class's names: Spot Reserved, Spot Cancelled, Thanks.</summary>
	DropIn
}
