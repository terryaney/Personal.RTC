using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Courts;

public static class BookingMembers
{
	public const int Limit = 100;

	/// <param name="query">Words that must each appear in the name or email; null or blank lists the busiest.</param>
	/// <param name="siteId">The site Guest and No Charge are read at; null for Guest meaning no membership anywhere.</param>
	/// <returns>Up to <see cref="Limit"/>, ordered by bookings in the last 12 months, then last and first name.</returns>
	public static async Task<IReadOnlyList<BookingDialog.Player>> SearchAsync( RtcDbContext db, string? query, DateOnly today, int? siteId )
	{
		var since = today.AddMonths( -12 );
		var members = Admin.Members.MemberSearch.Matching( db.Members.AsNoTracking().Where( m => m.MergedIntoMemberId == null ), query );

		var rows = await members
			.Select( m => new
			{
				m.Id,
				m.FirstName,
				m.LastName,
				m.Email,
				NoCharge = m.Memberships.Any( s => s.SiteId == siteId && s.NoCharge ),
				IsGuest = !m.Memberships.Any( s => siteId == null || s.SiteId == siteId ),
				Count = db.BookingPlayers.Count( p => p.MemberId == m.Id && p.Booking.Date >= since )
			} )
			.OrderByDescending( m => m.Count )
			.ThenBy( m => m.LastName )
			.ThenBy( m => m.FirstName )
			.Take( Limit )
			.ToListAsync();

		return [ .. rows.Select( m => new BookingDialog.Player( m.Id, $"{m.FirstName} {m.LastName}", m.Email, m.NoCharge, m.IsGuest ) ) ];
	}
}
