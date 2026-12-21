using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Courts;

public static class PaymentNeeded
{
	public sealed record Item( int? Id, int BookingId, string Name, string Where );

	/// <summary>The one danger callout, Staff Actions Needed: Confirm Member Reservations, Members Bringing Guests, Guest Payment Needed, then Closing Notifications, each shown when it has rows.</summary>
	public sealed record Callout( IReadOnlyList<MemberNotices.Item> Confirms, IReadOnlyList<MemberNotices.Guest> Guests, IReadOnlyList<Item> Payments, IReadOnlyList<ClosingNotices.Item> Closings );

	/// <returns>How many rows Staff Actions Needed shows for the site on the day, for the red badges on Home's See Court Availability and the nav's Court Availability.</returns>
	public static async Task<int> StaffActionsAsync( RtcDbContext db, int siteId, DateOnly date ) =>
		( await MemberNotices.ListAsync( db, siteId, date ) ).Count
		+ ( await MemberNotices.GuestsAsync( db, siteId, date ) ).Count
		+ ( await ListAsync( db, siteId, date ) ).Count
		+ ( await ClosingNotices.ListAsync( db, siteId, date ) ).Count;

	/// <returns>Today's <see cref="StaffActionsAsync"/> at the current season's site, which the badges' links open.</returns>
	public static async Task<int> StaffActionsTodayAsync( RtcDbContext db, DateOnly today )
	{
		var sites = await db.Sites.AsNoTracking().OrderBy( s => s.Id ).ToListAsync();
		var code = await CurrentSeason.TodayAsync( db, sites, today );

		return await StaffActionsAsync( db, sites.Single( s => s.Code == code ).Id, today );
	}

	public static async Task<IReadOnlyList<Item>> ListAsync( RtcDbContext db, int siteId, DateOnly date )
	{
		var bookings = await db.Bookings.AsNoTracking()
			.Where( b => b.SiteId == siteId && b.Date == date && !b.MovedInside
				&& ( b.Type == BookingType.Reservation || b.Type == BookingType.PrivateLesson || b.Type == BookingType.BirthdayParty || b.Type == BookingType.Program )
				&& ( b.BallMachine && b.BallMachinePaidBy == null || b.Players.Any( p => !p.IsMember && p.PaidBy == null ) ) )
			.Include( b => b.Site ).Include( b => b.Players ).ThenInclude( p => p.Member )
			.Include( b => b.Segments ).ThenInclude( s => s.Court ).AsSplitQuery()
			.OrderBy( b => b.Start ).ThenBy( b => b.Id ).ToListAsync();
		if ( bookings.Count == 0 ) return [];
		var hours = ( await SiteHours.LoadAsync( db, date, date ) ).For( siteId, date );
		var items = new List<Item>();
		foreach ( var booking in bookings.Where( b => b.Segments.All( s => hours.Covers( s.Start, s.End ) ) ) )
		{
			var where = Where( booking );
			var players = booking.Players.OrderBy( p => p.Sort ).ThenBy( p => p.Id );
			foreach ( var player in players.Where( p => !p.IsMember && p.PaidBy is null && ( booking.Type != BookingType.Program || p.RateCents > 0 ) ) )
				items.Add( new Item( player.Id, booking.Id, $"{player.Member.FirstName} {player.Member.LastName}", where ) );
			var fee = booking.MachineCharge( booking.Site.BallMachineFeeCents );
			if ( fee > 0 && booking.BallMachinePaidBy is null )
				items.Add( new Item( null, booking.Id, $"Ball Machine {ProgramCost.Money( fee )} ({players.First().Name})", where ) );
		}
		return items;
	}

	/// <returns>"Court 4, 4pm-5pm": the courts it starts on and its whole time. Needs its segments' courts.</returns>
	public static string Where( Booking booking )
	{
		var courts = booking.Segments.Where( s => s.Start == booking.Start ).Select( s => s.Court.Number ).Order().ToList();
		var court = courts.Count == 1 ? $"Court {courts[ 0 ]}" : $"Courts {string.Join( ", ", courts )}";

		return $"{court}, {OpenTimes.Range( booking.Start.Hour * 60 + booking.Start.Minute, booking.End.Hour * 60 + booking.End.Minute )}";
	}

	/// <param name="account">The staff member for the audit row, as <see cref="BookingAudits.Account"/> words it.</param>
	public static async Task<bool> SetMachineAsync( RtcDbContext db, string siteCode, int bookingId, PaymentMethod paidBy, string by, string account, DateTime now )
	{
		await using var transaction = await db.Database.BeginTransactionAsync();
		var booking = await BookingParts.WithParts( db ).Include( b => b.Site )
			.SingleOrDefaultAsync( b => b.Id == bookingId && b.Site.Code == siteCode && !b.MovedInside );
		if ( booking is null || booking.MachineCharge( booking.Site.BallMachineFeeCents ) <= 0 ) return false;
		var hours = ( await SiteHours.LoadAsync( db, booking.Date, booking.Date ) ).For( booking.SiteId, booking.Date );
		if ( booking.Segments.Any( s => !hours.Covers( s.Start, s.End ) ) ) return false;
		if ( booking.BallMachinePaidBy is { } previous ) return previous == paidBy;

		var before = BookingAudits.Take( booking );
		booking.BallMachineFeeCents ??= booking.Site.BallMachineFeeCents;
		booking.BallMachinePaidBy = paidBy;
		booking.UpdatedBy = by;
		booking.UpdatedAt = now;
		BookingAudits.AddChanged( db, before, booking, account, now );
		await db.SaveChangesAsync();
		await transaction.CommitAsync();
		return true;
	}

	/// <returns>False when the player isn't on a live Reservation or Private Lesson at the site (cancelled meanwhile, say).</returns>
	/// <param name="account">The staff member for the audit row, as <see cref="BookingAudits.Account"/> words it.</param>
	public static async Task<bool> SetAsync( RtcDbContext db, string siteCode, int playerId, PaymentMethod paidBy, string by, string account, DateTime now )
	{
		var booking = await BookingParts.WithParts( db )
			.SingleOrDefaultAsync( b => b.Players.Any( p => p.Id == playerId )
				&& b.Site.Code == siteCode
				&& ( b.Type == BookingType.Reservation || b.Type == BookingType.PrivateLesson || b.Type == BookingType.BirthdayParty || b.Type == BookingType.Program ) );

		if ( booking is null ) return false;

		var before = BookingAudits.Take( booking );
		booking.Players.Single( p => p.Id == playerId ).PaidBy = paidBy;
		booking.UpdatedBy = by;
		booking.UpdatedAt = now;
		BookingAudits.AddChanged( db, before, booking, account, now );
		await db.SaveChangesAsync();

		return true;
	}
}
