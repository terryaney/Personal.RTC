using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Courts;

/// <summary>
/// One court's stretch of a booking as the public may see it (RTC-04): the label, and only the names of members whose Display My Name is on.
/// Every public page reads bookings through this, so no other name reaches its HTML or JSON.
/// </summary>
/// <param name="Label">"Reservation", the PCT group's name when it's shown (else "PCT"), the class or program's name, "Private Lesson" or "Closed".</param>
/// <param name="Instructor">A Private Lesson's instructor, shown as "with {instructor}"; null otherwise.</param>
/// <param name="Reason">A Closed court's reason; null otherwise.</param>
/// <param name="Display">A Class / Program's Court Display line; null otherwise.</param>
public sealed record PublicBookingView( int BookingId, BookingType Type, int Court, TimeOnly Start, TimeOnly End, string Label, string? Instructor, string? Reason, IReadOnlyList<string> Names, string? Display = null )
{
	/// <returns>The site's bookings holding a court on <paramref name="date"/>, by court and start; cancelled and moved-inside bookings are left out.</returns>
	public static async Task<IReadOnlyList<PublicBookingView>> ListAsync( RtcDbContext db, int siteId, DateOnly date )
	{
		var rows = await db.BookingSegments.AsNoTracking()
			.Where( s => s.Booking.SiteId == siteId && s.Booking.Date == date && s.Booking.CancelledAt == null && !s.Booking.MovedInside )
			.OrderBy( s => s.Court.Number ).ThenBy( s => s.Start )
			.Select( s => new
			{
				s.BookingId,
				s.Court.Number,
				s.Start,
				s.End,
				s.Booking.Type,
				GroupName = s.Booking.PctGroup != null && s.Booking.PctGroup.DisplayName ? s.Booking.PctGroup.Name : null,
				Program = new ProgramNames.Link( s.Booking.SiteProgramId, s.Booking.ProgramScheduleKey, s.Booking.ProgramLevelKey, s.Booking.EventId, s.Booking.ProgramName, s.Booking.ProgramSchedule, s.Booking.ProgramLevel ),
				s.Booking.CourtDisplay,
				s.Booking.Instructor,
				s.Booking.Reason,
				Names = s.Booking.Players
					.Where( p => p.CourtRateId != null && p.Member.DisplayMyName && p.IsMember )
					.OrderBy( p => p.Sort )
					.Select( p => p.Member.FirstName + " " + p.Member.LastName )
					.ToList()
			} )
			.ToListAsync();

		var names = rows.Any( r => r.Type == BookingType.Program ) ? await ProgramNames.LoadAsync( db, siteId ) : null;

		return [ .. rows.Select( r => new PublicBookingView(
			r.BookingId,
			r.Type,
			r.Number,
			r.Start,
			r.End,
			r.Type switch
			{
				BookingType.Reservation => "Reservation",
				BookingType.Pct => r.GroupName ?? PctGroup.DefaultLabel,
				BookingType.Program => names!.For( r.Program ).BookingTitle ?? "Class",
				BookingType.PrivateLesson => "Private Lesson",
				_ => "Closed"
			},
			r.Type == BookingType.PrivateLesson && !string.IsNullOrWhiteSpace( r.Instructor ) ? r.Instructor : null,
			r.Type == BookingType.Closed && !string.IsNullOrWhiteSpace( r.Reason ) ? r.Reason : null,
			r.Names,
			r.Type == BookingType.Program && !string.IsNullOrWhiteSpace( r.CourtDisplay ) ? r.CourtDisplay : null
		) ) ];
	}
}
