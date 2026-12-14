namespace Rtc.Web.Data;

public class Site
{
	public int Id { get; set; }
	public required string Code { get; set; }
	public required string Name { get; set; }
	public string? Tagline { get; set; }
	public string? Summary { get; set; }
	public string? Address { get; set; }
	public string? MapUrl { get; set; }
	public string? Phone { get; set; }
	public int? PhotoId { get; set; }
	public MediaFile? Photo { get; set; }
	public DateOnly? ProgramsStart { get; set; }
	public DateOnly? RegistrationOpens { get; set; }
	public DateOnly? RegistrationCloses { get; set; }
	public int? BrochureDocumentId { get; set; }
	public Document? BrochureDocument { get; set; }
	public int BookingWindowDays { get; set; }
	/// <summary>Upcoming reservations a signed-in member may have made at the site at once.</summary>
	public int MaxActivePublicBookings { get; set; }
	public int? GuestFeeCents { get; set; }
	/// <summary>The public's ball machine fee per booking; a booking with any member is free.</summary>
	public int? BallMachineFeeCents { get; set; }
	public int? MembershipProcessingFeeCents { get; set; }
	public int? MembershipCancelFeeCents { get; set; }
	public decimal? PrepayDiscountPercent { get; set; }
	/// <summary>When staff put the site in Seasonal Maintenance Mode (club time); null when it isn't in the mode.</summary>
	public DateTime? MaintenanceStartedAt { get; set; }
}
