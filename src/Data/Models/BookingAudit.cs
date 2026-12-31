using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Rtc.Web.Data;

/// <summary>Moved: only the date, time or courts changed. Changed: anything else on a booking that stays.</summary>
public enum BookingAuditAction { Created, Changed, Moved, Deleted, DropInAdded, DropInRemoved }

/// <summary>One change to a booking: who made it, when, and what changed. No foreign keys: the row outlives the booking, series and rates it describes.</summary>
public class BookingAudit
{
	public int Id { get; set; }
	public int SiteId { get; set; }
	/// <summary>The booking changed; a series row's first date. Not a foreign key, so it stays after a delete.</summary>
	public int? BookingId { get; set; }
	/// <summary>The booking's series when it has one. Not a foreign key.</summary>
	public int? SeriesId { get; set; }
	public BookingAuditAction Action { get; set; }
	/// <summary>The change lowered what the booking charges: a waived fee, a cheaper rate, a player removed, a shorter time. Unchecking Paid lowers nothing: the charge is still owed.</summary>
	public bool ReducesCharge { get; set; }
	/// <summary>Made by a closure: a Closed booking over it, or Cancel All outside open hours.</summary>
	public bool ByClosure { get; set; }
	/// <summary>Club time.</summary>
	public DateTime ActionAt { get; set; }
	/// <summary>"Pat Quinlan (pat@example.com)": the staff member or member, as text.</summary>
	public required string Account { get; set; }
	/// <summary>The delete confirm's reason, the closure's name, or why a member left; null for none.</summary>
	public string? Reason { get; set; }
	/// <summary>The booking's date; a series row's first date.</summary>
	public DateOnly Date { get; set; }
	/// <summary>A series row's last date; null otherwise.</summary>
	public DateOnly? ThroughDate { get; set; }
	public TimeOnly Start { get; set; }
	public TimeOnly End { get; set; }
	/// <summary>"3, 4".</summary>
	public required string Courts { get; set; }
	/// <summary>As the Bookings CSV's Type column.</summary>
	public required string Type { get; set; }
	/// <summary>As the Bookings CSV's Group / Program / Instructor column.</summary>
	public string? GroupProgramInstructor { get; set; }
	/// <summary>Stored as JSON, with "Kind" naming the record.</summary>
	public required BookingAuditDetails Details { get; set; }

	/// <summary>A booking not saved yet: the save fills <see cref="BookingId"/> and <see cref="SeriesId"/> from it once it has ids.</summary>
	[NotMapped]
	public Booking? Subject { get; set; }
}

[JsonPolymorphic( TypeDiscriminatorPropertyName = "Kind" )]
[JsonDerivedType( typeof( CreatedDetails ), "Created" )]
[JsonDerivedType( typeof( ChangedDetails ), "Changed" )]
[JsonDerivedType( typeof( DeletedBookingDetails ), "DeletedBooking" )]
[JsonDerivedType( typeof( DeletedSeriesDetails ), "DeletedSeries" )]
[JsonDerivedType( typeof( DropInDetails ), "DropIn" )]
public abstract record BookingAuditDetails
{
	public static readonly JsonSerializerOptions Json = new()
	{
		DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
		Converters = { new JsonStringEnumConverter() }
	};
}

/// <param name="MemberOrGuest">"Member" or "Guest", at the booking's site when it was booked.</param>
/// <param name="RateType">As the Bookings CSV's Rate Type: the court rate's name, "Private Lesson" or "Per visit"; null in a series delete.</param>
/// <param name="Paid">"Cash", "Credit", "Charge" or null for not paid; always null in a series delete.</param>
/// <param name="Payer">The member who paid for a guest, by name; null otherwise.</param>
public sealed record AuditPlayer( string Name, string MemberOrGuest, string? RateType = null, string? Paid = null, string? Payer = null );

/// <param name="Count">How many dates were booked: more than 1 for a series, through the row's ThroughDate.</param>
/// <param name="Fields">Each booking field with a value, as <see cref="Change"/> names it, e.g. ("Desk Notes", "Call first").</param>
public sealed record CreatedDetails( int Count, IReadOnlyList<AuditPlayer> Players, IReadOnlyList<Change> Fields ) : BookingAuditDetails;

/// <param name="Count">How many dates changed: more than 1 for Edit This and All That Follow.</param>
/// <param name="Reductions">The changes that lowered the charge; empty when none did.</param>
public sealed record ChangedDetails( IReadOnlyList<Change> Changes, IReadOnlyList<Reduction> Reductions, int Count = 1 ) : BookingAuditDetails;

/// <param name="BallMachinePaid">"Cash" or "Credit"; null when not paid or not charged.</param>
public sealed record DeletedBookingDetails( IReadOnlyList<AuditPlayer> Players, int BallMachines, string? BallMachinePaid ) : BookingAuditDetails;

/// <param name="Players">Each player once, across every date deleted.</param>
public sealed record DeletedSeriesDetails( int Count, DateOnly First, DateOnly Last, IReadOnlyList<AuditPlayer> Players, int BallMachines ) : BookingAuditDetails;

/// <param name="Online">The member added or removed themselves; false when staff did.</param>
public sealed record DropInDetails( AuditPlayer Player, bool Online ) : BookingAuditDetails;

/// <param name="Field">"Date", "Time", "Courts", "Type", "Group", "Program", "Court Display", "Instructor", "Reason", "Ball Machine", "Ball Machine Paid", "Desk Notes", "Status"; for a player "Player", "Rate", "Guest Fee" or "Paid".</param>
/// <param name="Player">The player's name for a player field; null otherwise.</param>
/// <param name="Before">The value before; null when it had none, or the player was added.</param>
/// <param name="After">The value after; null when cleared, or the player was removed.</param>
public sealed record Change( string Field, string? Player, string? Before, string? After );

public enum ReductionKind { FeeWaived, OverrideAdded, OverrideLowered, PlayerRemoved, RateCheaper, BallMachineRemoved, Shortened, CourtDropped }

/// <param name="Player">Null for the ball machine.</param>
/// <param name="Before">"$10" (guest fee), "Prime-Time $30/hr", "Custom $20/hr", "$5" (ball machine fee), "5:00-6:30pm" (Shortened) or "3, 4" (CourtDropped).</param>
/// <param name="After">The same after the save; null when removed.</param>
public sealed record Reduction( ReductionKind Kind, string? Player, string? Before, string? After );
