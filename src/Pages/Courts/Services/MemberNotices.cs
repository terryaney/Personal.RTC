using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Courts;

/// <summary>Reservations members made or changed that staff haven't confirmed (<see cref="BookingStatus.Member"/>): the Confirm Member Reservations list, Members Bringing Guests and the staff alerts.</summary>
public static class MemberNotices
{
	/// <param name="Title">"Terry Aney Court 4, 4pm-5pm with ball machine": who made it, where and when.</param>
	/// <param name="Players">"Terry Aney, CT · Pat Quinlan, NC".</param>
	public sealed record Item( int BookingId, string Title, string Players );

	/// <param name="Day">"Today" or "Tomorrow".</param>
	/// <param name="Path">The booking's Court Availability page, app-relative ("~/courts/indoor?date=...").</param>
	/// <param name="Key">The booking and when it last changed: a change after staff confirmed it alerts again.</param>
	public sealed record Alert( int BookingId, string Day, string Site, string Title, string Players, string Path, string Key );

	/// <param name="Title">As <see cref="Item.Title"/>.</param>
	/// <param name="Phone">The member's phone; null when they have none on file.</param>
	/// <param name="Players">As <see cref="Item.Players"/>.</param>
	public sealed record Guest( int BookingId, string Title, string? Phone, string Players );

	/// <summary>The staff poll's answer: alerts to toast, and the count for the Staff Actions Needed badges.</summary>
	public sealed record Poll( IReadOnlyList<Alert> Alerts, int StaffActions );

	public const int AlertDays = 2;

	/// <returns>The day's unconfirmed member reservations, less those bringing guests, which Members Bringing Guests lists instead.</returns>
	public static async Task<IReadOnlyList<Item>> ListAsync( RtcDbContext db, int siteId, DateOnly date ) =>
		[ .. ( await PendingAsync( db, b => b.SiteId == siteId && b.Date == date && !b.BringingGuest ) ).Select( b => Of( b ) ) ];

	/// <returns>The day's reservations whose member is bringing guests, by start: staff contact them for the guests' names.</returns>
	public static async Task<IReadOnlyList<Guest>> GuestsAsync( RtcDbContext db, int siteId, DateOnly date )
	{
		var bookings = await LoadAsync( db.Bookings.Where( b => b.SiteId == siteId && b.Date == date && b.BringingGuest && b.Type == BookingType.Reservation ) );

		return [ .. bookings.Select( b =>
		{
			var item = Of( b, false );
			return new Guest( b.Id, item.Title, string.IsNullOrWhiteSpace( b.CreatedByMember?.Phone ) ? null : b.CreatedByMember.Phone, item.Players );
		} ) ];
	}

	/// <returns>Today's and tomorrow's unconfirmed member reservations at every site, today first.</returns>
	public static async Task<IReadOnlyList<Alert>> AlertsAsync( RtcDbContext db, DateTime now )
	{
		var today = DateOnly.FromDateTime( now );
		var last = today.AddDays( AlertDays - 1 );
		var bookings = await PendingAsync( db, b => b.Date >= today && b.Date <= last );

		return [ .. bookings.OrderBy( b => b.Date ).ThenBy( b => b.Site.Id ).ThenBy( b => b.Start ).Select( b =>
		{
			var item = Of( b );
			return new Alert( b.Id, b.Date == today ? "Today" : "Tomorrow", b.Site.Name, item.Title, item.Players, WeekStrip.Path( b.Site.Code, b.Date, today ), $"{b.Id}:{( b.UpdatedAt ?? b.CreatedAt ).Ticks}" );
		} ) ];
	}

	/// <summary>Confirm Booking: staff accept a member's reservation as it is.</summary>
	/// <returns>False when it's gone or already confirmed.</returns>
	/// <param name="account">The staff member for the audit row, as <see cref="BookingAudits.Account"/> words it.</param>
	public static async Task<bool> ConfirmAsync( RtcDbContext db, int siteId, int bookingId, string staff, string account, DateTime now )
	{
		var booking = await BookingParts.WithParts( db ).SingleOrDefaultAsync( b => b.Id == bookingId && b.SiteId == siteId && b.Status == BookingStatus.Member );
		if ( booking is null ) return false;

		var before = BookingAudits.Take( booking );
		booking.Status = BookingStatus.Confirmed;
		booking.UpdatedBy = staff;
		booking.UpdatedAt = now;
		BookingAudits.AddChanged( db, before, booking, account, now );
		await db.SaveChangesAsync();

		return true;
	}

	private static Task<List<Booking>> PendingAsync( RtcDbContext db, Expression<Func<Booking, bool>> where ) =>
		LoadAsync( db.Bookings.Where( b => b.Status == BookingStatus.Member ).Where( where ) );

	private static Task<List<Booking>> LoadAsync( IQueryable<Booking> bookings ) =>
		bookings.AsNoTracking()
			.Where( b => !b.MovedInside )
			.Include( b => b.Site )
			.Include( b => b.CreatedByMember )
			.Include( b => b.Players ).ThenInclude( p => p.CourtRate )
			.Include( b => b.Segments ).ThenInclude( s => s.Court )
			.AsSplitQuery()
			.OrderBy( b => b.Start ).ThenBy( b => b.Id )
			.ToListAsync();

	/// <param name="guestNote">Ends the title ", bringing guests" when the member is; off where the list already says so.</param>
	private static Item Of( Booking booking, bool guestNote = true )
	{
		var by = booking.CreatedByMember is { } m ? $"{m.FirstName} {m.LastName} " : "";
		var players = booking.Players.OrderBy( p => p.Sort ).Select( p => p.CourtRate is { } rate ? $"{p.Name}, {BookingDialog.Initials( rate.Name )}" : p.Name );

		return new Item( booking.Id, $"{by}{PaymentNeeded.Where( booking )}{( booking.BallMachine ? " with ball machine" : "" )}{( guestNote && booking.BringingGuest ? ", bringing guests" : "" )}", string.Join( " · ", players ) );
	}
}
