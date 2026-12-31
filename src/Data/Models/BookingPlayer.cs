namespace Rtc.Web.Data;

/// <summary>Charge puts a guest's payment on the account of <see cref="BookingPlayer.PaidByMemberId"/>.</summary>
public enum PaymentMethod { Cash, Credit, Charge }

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
	/// <summary>The member on the same booking who paid for this guest; null when the player paid themselves.</summary>
	public int? PaidByMemberId { get; set; }
	/// <summary>Null for a private lesson or a program visit.</summary>
	public int? CourtRateId { get; set; }
	public CourtRate? CourtRate { get; set; }
	/// <summary>Cents per court hour, per program visit, or for the full private lesson before splitting by student count.</summary>
	public int RateCents { get; set; }
	public int Sort { get; set; }
	/// <summary>Club time a member added themselves to a drop-in class; null when staff added them.</summary>
	public DateTime? MemberAddedAt { get; set; }
}
