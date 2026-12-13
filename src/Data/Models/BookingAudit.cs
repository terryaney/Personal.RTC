using System.Text.Json;
using System.Text.Json.Serialization;

namespace Rtc.Web.Data;

public enum BookingAuditAction { Deleted, ChargeReduced }

/// <summary>A deleted booking or a lowered charge. No foreign keys: the row outlives the booking, series and rates it describes.</summary>
public class BookingAudit
{
	public int Id { get; set; }
	public int SiteId { get; set; }
	public BookingAuditAction Action { get; set; }
	/// <summary>Deleted by a closure: a Closed booking over it, or Cancel All outside open hours.</summary>
	public bool ByClosure { get; set; }
	/// <summary>Club time.</summary>
	public DateTime ActionAt { get; set; }
	/// <summary>"Pat Quinlan (pat@example.com)": the staff member, as text.</summary>
	public required string Account { get; set; }
	/// <summary>The delete confirm's reason, or the closure's name; null for none.</summary>
	public string? Reason { get; set; }
	/// <summary>The booking's date; a series delete's first date.</summary>
	public DateOnly Date { get; set; }
	/// <summary>A series delete's last date; null otherwise.</summary>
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
}

[JsonPolymorphic( TypeDiscriminatorPropertyName = "Kind" )]
[JsonDerivedType( typeof( DeletedBookingDetails ), "DeletedBooking" )]
[JsonDerivedType( typeof( DeletedSeriesDetails ), "DeletedSeries" )]
[JsonDerivedType( typeof( ChargeReducedDetails ), "ChargeReduced" )]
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
/// <param name="Paid">"Cash", "Credit" or null for not paid; always null in a series delete.</param>
public sealed record AuditPlayer( string Name, string MemberOrGuest, string? RateType = null, string? Paid = null );

/// <param name="BallMachinePaid">"Cash" or "Credit"; null when not paid or not charged.</param>
public sealed record DeletedBookingDetails( IReadOnlyList<AuditPlayer> Players, int BallMachines, string? BallMachinePaid ) : BookingAuditDetails;

/// <param name="Players">Each player once, across every date deleted.</param>
public sealed record DeletedSeriesDetails( int Count, DateOnly First, DateOnly Last, IReadOnlyList<AuditPlayer> Players, int BallMachines ) : BookingAuditDetails;

public enum ReductionKind { FeeWaived, OverrideAdded, OverrideLowered, PlayerRemoved, RateCheaper, BallMachineRemoved, PaidUnchecked, Shortened, CourtDropped }

/// <param name="Player">Null for the ball machine.</param>
/// <param name="Before">"$10" (guest fee), "Prime-Time $30/hr", "Custom $20/hr", "Cash", "$5" (ball machine fee), "5:00-6:30pm" (Shortened) or "3, 4" (CourtDropped).</param>
/// <param name="After">The same after the save; null when removed or unchecked.</param>
public sealed record Reduction( ReductionKind Kind, string? Player, string? Before, string? After );

public sealed record ChargeReducedDetails( IReadOnlyList<Reduction> Reductions ) : BookingAuditDetails;
