namespace Rtc.Web.Data;

public enum PaymentMethod { Cash, Credit }

public class BookingPlayer
{
	public int Id { get; set; }
	public int BookingId { get; set; }
	public Booking Booking { get; set; } = null!;
	/// <summary>A typed guest is a <see cref="Data.Member"/> row too.</summary>
	public int MemberId { get; set; }
	public Member Member { get; set; } = null!;
	/// <summary>The name as picked or typed when booked, kept if the member is renamed or merged.</summary>
	public required string Name { get; set; }
	public bool IsMember { get; set; }
	/// <summary>A guest's guest fee waived on this booking only.</summary>
	public bool GuestFeeWaived { get; set; }
	/// <summary>The guest fee in cents when booked, before any waiver.</summary>
	public int GuestFeeCents { get; set; }
	/// <summary>Null until the player has paid.</summary>
	public PaymentMethod? PaidBy { get; set; }
	/// <summary>Null for a program visit, which is not priced by court time.</summary>
	public int? CourtRateId { get; set; }
	public CourtRate? CourtRate { get; set; }
	/// <summary>The hourly court rate or, without a court rate, the attendee's flat per-visit charge.</summary>
	public int RateCents { get; set; }
	public int Sort { get; set; }
}
