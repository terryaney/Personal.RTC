using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Courts;

/// <summary>The booking dialog's Players picker: active members and guests, busiest reservers first (RTC-04).</summary>
public static class BookingMembers
{
	public const int Limit = 100;

	/// <param name="query">Words that must each appear in the name or email; null or blank lists the busiest.</param>
	/// <returns>Up to <see cref="Limit"/>, ordered by bookings in the last 12 months, then last and first name.</returns>
	public static async Task<IReadOnlyList<BookingDialog.Player>> SearchAsync( RtcDbContext db, string? query, DateOnly today )
	{
		var since = today.AddMonths( -12 );
		var members = db.Members.AsNoTracking().Where( m => m.Active );

		foreach ( var word in ( query ?? "" ).Split( ' ', StringSplitOptions.RemoveEmptyEntries ) )
		{
			var like = $"%{word.Replace( "\\", "\\\\" ).Replace( "%", "\\%" ).Replace( "_", "\\_" )}%";
			members = members.Where( m => EF.Functions.Like( m.FirstName + " " + m.LastName + " " + ( m.Email ?? "" ), like, "\\" ) );
		}

		var rows = await members
			.Select( m => new
			{
				m.Id,
				m.FirstName,
				m.LastName,
				m.Email,
				m.NoCharge,
				m.DisplayMyName,
				m.IsGuest,
				Count = db.BookingPlayers.Count( p => p.MemberId == m.Id && p.Booking.CancelledAt == null && p.Booking.Date >= since )
			} )
			.OrderByDescending( m => m.Count )
			.ThenBy( m => m.LastName )
			.ThenBy( m => m.FirstName )
			.Take( Limit )
			.ToListAsync();

		return [ .. rows.Select( m => new BookingDialog.Player( m.Id, $"{m.FirstName} {m.LastName}", m.Email, m.NoCharge, m.DisplayMyName, m.IsGuest ) ) ];
	}
}
