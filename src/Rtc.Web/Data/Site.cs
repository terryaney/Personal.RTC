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
	public string? PhotoPath { get; set; }
	public DateOnly? ProgramsStart { get; set; }
	public DateOnly? RegistrationOpens { get; set; }
	public DateOnly? RegistrationCloses { get; set; }
	public int? BrochureDocumentId { get; set; }
	public Document? BrochureDocument { get; set; }
	public int BookingWindowDays { get; set; }
	public int? GuestFeeCents { get; set; }
	public int? CourtRateCents { get; set; }
	public int? CourtRatePrimeCents { get; set; }
	public TimeOnly? PrimeStartsAt { get; set; }
	public int? PctRateCents { get; set; }
	public DateOnly? PctFirstDate { get; set; }
	public DateOnly? PctLastDate { get; set; }
	public string? PctNote { get; set; }
	public int? MembershipProcessingFeeCents { get; set; }
	public int? MembershipCancelFeeCents { get; set; }
	public decimal? PrepayDiscountPercent { get; set; }
	public string? FamilyDayText { get; set; }
	public int? WeekdayPlayPackageCents { get; set; }
}
