using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Courts;

/// <summary>Payment Needed: every player not yet paid on a Reservation or Private Lesson that day, for the staff callout (RTC-04). Staff screens only.</summary>
public static class PaymentNeeded
{
	/// <param name="Id">The <see cref="BookingPlayer"/> row.</param>
	/// <param name="Where">"Court 4, 4pm-5pm": the courts the booking starts on and its whole time.</param>
	public sealed record Player( int Id, int BookingId, string Name, string Where );

	/// <returns>Ordered by the booking's start, then its players' order.</returns>
	public static async Task<IReadOnlyList<Player>> ListAsync( RtcDbContext db, int siteId, DateOnly date )
	{
		var rows = await db.BookingPlayers.AsNoTracking()
			.Where( p => p.PaidBy == null
				&& p.Booking.SiteId == siteId
				&& p.Booking.Date == date
				&& p.Booking.CancelledAt == null
				&& !p.Booking.MovedInside
				&& ( p.Booking.Type == BookingType.Reservation || p.Booking.Type == BookingType.PrivateLesson || p.Booking.Type == BookingType.Program && p.RateCents > 0 ) )
			.Select( p => new
			{
				p.Id,
				Name = p.Member.FirstName + " " + p.Member.LastName,
				p.BookingId,
				p.Booking.Start,
				p.Booking.End,
				p.Sort,
				Courts = p.Booking.Segments.Where( s => s.Start == p.Booking.Start ).Select( s => s.Court.Number ).ToList()
			} )
			.ToListAsync();

		return [ .. rows
			.OrderBy( r => r.Start ).ThenBy( r => r.BookingId ).ThenBy( r => r.Sort )
			.Select( r => new Player( r.Id, r.BookingId, r.Name, $"{Courts( r.Courts )}, {OpenTimes.Range( Minutes( r.Start ), Minutes( r.End ) )}" ) ) ];

		static string Courts( List<int> numbers )
		{
			numbers.Sort();

			return numbers.Count == 1 ? $"Court {numbers[ 0 ]}" : $"Courts {string.Join( ", ", numbers )}";
		}

		static int Minutes( TimeOnly time ) => time.Hour * 60 + time.Minute;
	}

	/// <returns>False when the player isn't on a live Reservation or Private Lesson at the site (cancelled meanwhile, say).</returns>
	public static async Task<bool> SetAsync( RtcDbContext db, string siteCode, int playerId, PaymentMethod paidBy, string by, DateTime now )
	{
		var booking = await BookingHistory.WithParts( db )
			.SingleOrDefaultAsync( b => b.Players.Any( p => p.Id == playerId )
				&& b.Site.Code == siteCode
				&& b.CancelledAt == null
				&& ( b.Type == BookingType.Reservation || b.Type == BookingType.PrivateLesson || b.Type == BookingType.Program ) );

		if ( booking is null ) return false;

		var before = BookingHistory.Snapshot( booking );

		booking.Players.Single( p => p.Id == playerId ).PaidBy = paidBy;
		booking.UpdatedBy = by;
		booking.UpdatedAt = now;
		BookingHistory.Add( db, booking, HistoryAction.Modified, before, BookingHistory.Snapshot( booking ), by, now );
		await db.SaveChangesAsync();

		return true;
	}
}
