using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Courts;

/// <summary>Staff's Closing Notifications, in the Payment Needed callout: the day's bookings a closure left outside open hours, for the desk to tell or cancel.</summary>
public static class ClosingNotices
{
	public const string CancelReason = "Cancelled due to site closure.";

	/// <param name="Title">"Reservation", a PCT group's name, "Private w/Ani Bulbulian" or a program's name.</param>
	/// <param name="Where">"Court 4, 8am-9am", as Payment Needed words it.</param>
	/// <param name="Call">Reservations and PCT groups: "Pat Quinlan (507-555-0100) · Sam Ward", members and guests; null for lessons and programs, whose pro tells them.</param>
	public sealed record Item( int BookingId, string Title, string Where, string? Call );

	public static async Task<IReadOnlyList<Item>> ListAsync( RtcDbContext db, int siteId, DateOnly date )
	{
		var bookings = await BookingParts.WithParts( db ).AsNoTracking()
			.Include( b => b.PctGroup!.Members ).ThenInclude( m => m.Member )
			.Where( b => b.SiteId == siteId && b.Date == date && !b.MovedInside && b.Type != BookingType.Closed )
			.OrderBy( b => b.Start ).ThenBy( b => b.Id )
			.ToListAsync();
		if ( bookings.Count == 0 ) return [];

		var hours = ( await SiteHours.LoadAsync( db, date, date ) ).For( siteId, date );

		return [ .. bookings.Where( b => b.Segments.Any( s => !hours.Covers( s.Start, s.End ) ) )
			.Select( b => new Item( b.Id, Title( b ), PaymentNeeded.Where( b ), Call( b ) ) ) ];
	}

	private static string Title( Booking booking ) => booking.Type switch
	{
		BookingType.Pct => booking.PctGroup?.Name ?? PctGroup.DefaultLabel,
		BookingType.PrivateLesson when !string.IsNullOrWhiteSpace( booking.Instructor ) => $"Private w/{booking.Instructor}",
		_ => BookingSave.Title( booking )
	};

	private static string? Call( Booking booking )
	{
		if ( booking.Type is not ( BookingType.Reservation or BookingType.Pct ) ) return null;

		var people = ( booking.PctGroup?.Members.OrderBy( m => m.Id ).Select( m => m.Member ) ?? [] )
			.Concat( booking.Players.OrderBy( p => p.Sort ).ThenBy( p => p.Id ).Select( p => p.Member ) )
			.DistinctBy( m => m.Id )
			.Select( m => string.IsNullOrWhiteSpace( m.Phone ) ? $"{m.FirstName} {m.LastName}" : $"{m.FirstName} {m.LastName} ({m.Phone})" )
			.ToList();

		return people.Count == 0 ? null : string.Join( " · ", people );
	}
}
