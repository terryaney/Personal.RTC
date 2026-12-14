using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Courts;

/// <summary>What a signed-in member sees and may do on Court Availability (RTC-04 "Member reservations"): their own name on bookings they're on, their own reservations to change, and drop-in classes to join.</summary>
public static class MemberBookings
{
	/// <param name="SiteMember">Has a membership at the site, so may book and join there.</param>
	/// <param name="Active">Upcoming reservations they made at the site.</param>
	/// <param name="Max">The site's <see cref="Site.MaxActivePublicBookings"/>.</param>
	public sealed record Status( int MemberId, string Name, bool SiteMember, int Active, int Max )
	{
		public bool CanBook => SiteMember && Active < Max;

		/// <returns>The line under the page's lede: how many reservations they hold, or why they can't book here.</returns>
		public string Text( string siteName ) =>
			!SiteMember ? $"You aren't a member at the {siteName}, so call the desk to book here."
			: Active >= Max ? $"You have {Active} of {Max} upcoming reservations, the most you can hold."
			: $"You have {Active} of {Max} upcoming reservations. Pick a time to book.";

		/// <returns>What booking shows instead of the dialog once they hold <see cref="Max"/>; null while they can book.</returns>
		public string? Limit( string siteName ) => SiteMember && Active >= Max
			? $"You've already booked your maximum of {Max} upcoming reservations at the {siteName}."
			: null;
	}

	public static async Task<Status?> StatusAsync( RtcDbContext db, Site site, int memberId, DateTime now )
	{
		var member = await db.Members.AsNoTracking()
			.Where( m => m.Id == memberId )
			.Select( m => new { m.FirstName, m.LastName, SiteMember = m.Memberships.Any( s => s.SiteId == site.Id ) } )
			.SingleOrDefaultAsync();
		if ( member is null ) return null;

		return new Status( memberId, $"{member.FirstName} {member.LastName}", member.SiteMember, await ActiveAsync( db, site, memberId, now ), site.MaxActivePublicBookings );
	}

	/// <param name="except">A booking being changed, left out of the count.</param>
	/// <returns>Reservations the member made at the site that haven't ended and start within the public booking window.</returns>
	public static async Task<int> ActiveAsync( RtcDbContext db, Site site, int memberId, DateTime now, int? except = null )
	{
		var today = DateOnly.FromDateTime( now );
		var last = today.AddDays( site.BookingWindowDays );
		var time = TimeOnly.FromDateTime( now );

		return await db.Bookings.CountAsync( b => b.SiteId == site.Id && b.CreatedByMemberId == memberId && b.Id != except
			&& b.Type == BookingType.Reservation && b.Date <= last && ( b.Date > today || b.Date == today && b.End > time ) );
	}

	/// <returns>Club time is before the booking's start, so a member may still change it or join it.</returns>
	public static bool NotStarted( DateOnly date, TimeOnly start, DateTime now ) =>
		date > DateOnly.FromDateTime( now ) || date == DateOnly.FromDateTime( now ) && start > TimeOnly.FromDateTime( now );

	/// <returns>The public's items, with the member's name on bookings they're on, their own upcoming reservations open to change, and each drop-in class's spots and whether they can join or leave it.</returns>
	public static async Task<IReadOnlyList<CourtSchedule.Item>> ItemsAsync( RtcDbContext db, CourtDay day, Site site, Status member, DateTime now )
	{
		var memberId = member.MemberId;
		var mine = await db.Bookings.AsNoTracking()
			.Where( b => b.SiteId == site.Id && b.Date == day.Date && !b.MovedInside
				&& ( b.CreatedByMemberId == memberId || b.Players.Any( p => p.MemberId == memberId )
					|| b.Type == BookingType.Program && b.SiteProgram != null && b.SiteProgram.RecordDropInNames ) )
			.Select( b => new
			{
				b.Id,
				b.Type,
				b.Start,
				Created = b.CreatedByMemberId == memberId,
				Playing = b.Players.Any( p => p.MemberId == memberId ),
				DropIn = b.Type == BookingType.Program && b.SiteProgram != null && b.SiteProgram.RecordDropInNames,
				Cap = b.SiteProgram != null ? b.SiteProgram.MaxDropIns : null,
				Count = b.Players.Count
			} )
			.ToDictionaryAsync( b => b.Id );

		return [ .. CourtSchedule.Public( day ).Select( item =>
		{
			if ( !mine.TryGetValue( item.BookingId, out var b ) ) return item;

			var open = NotStarted( day.Date, b.Start, now );
			var spots = b.DropIn && b.Cap is { } cap ? b.Count >= cap ? "Group Full" : $"{b.Count} of {cap} spots filled" : null;
			var attend = !b.DropIn || !open ? null
				: b.Playing ? AttendLeave
				: b.Cap is { } most && b.Count >= most ? AttendFull
				: member.SiteMember ? AttendJoin : null;

			return item with
			{
				Who = CourtSchedule.Join( item.Who, b.Playing ? member.Name : null, spots ),
				Mine = b.Created && b.Type == BookingType.Reservation && open,
				Attend = attend
			};
		} ) ];
	}

	public const string AttendJoin = "join";
	public const string AttendLeave = "leave";
	public const string AttendFull = "full";
}
