using System.Globalization;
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

		/// <returns>The line under the page's lede when they can't book here, and why; null while they can.</returns>
		public string? Text( string siteName ) =>
			!SiteMember ? $"You aren't a member at the {siteName}, so call the desk to book here."
			: Active >= Max ? $"You have {Active} of {Max} upcoming reservations, the most you can hold."
			: null;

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
				OnlineAt = b.CreatedByMemberId != null ? b.CreatedAt : (DateTime?)null,
				Playing = b.Players.Any( p => p.MemberId == memberId ),
				Added = b.Players.Where( p => p.MemberId == memberId ).Select( p => p.MemberAddedAt ).FirstOrDefault(),
				DropIn = b.Type == BookingType.Program && b.SiteProgram != null && b.SiteProgram.RecordDropInNames,
				Cap = b.SiteProgram != null ? b.SiteProgram.MaxDropIns : null,
				Count = b.Players.Count
			} )
			.ToDictionaryAsync( b => b.Id );

		return [ .. CourtSchedule.Public( day ).Select( item =>
		{
			if ( !mine.TryGetValue( item.BookingId, out var b ) ) return item;

			var open = NotStarted( day.Date, b.Start, now );
			var attend = !b.DropIn || !open ? null
				: b.Playing ? AttendLeave
				: b.Cap is { } most && b.Count >= most ? AttendFull
				: member.SiteMember ? AttendJoin : null;

			return item with
			{
				Who = CourtSchedule.Join( item.Who, b.Playing ? member.Name : null ),
				Mine = b.Created && b.Type == BookingType.Reservation && open,
				Attend = attend,
				AttendCounts = attend == AttendLeave && MemberBooking.CancelCounts( b.Added, day.Date, b.Start, now ),
				Menu = b.Type != BookingType.Reservation || !open ? null : b.Created ? MenuOwn : !b.Playing ? null : b.Count >= GroupPlayers ? MenuGroup : MenuShared,
				CancelCounts = MemberBooking.CancelCounts( b.OnlineAt, day.Date, b.Start, now )
			};
		} ) ];
	}

	/// <summary>A row of My Bookings.</summary>
	/// <param name="Type">"Reservation", the class name or "Private".</param>
	/// <param name="When">"Tue, Dec 15".</param>
	/// <param name="Courts">"Court 4" or "Court 4, 5".</param>
	/// <param name="Instructor">A class's or lesson's instructor; null for none.</param>
	/// <param name="Players">The other players on a reservation, by name.</param>
	/// <param name="Menu">As <see cref="CourtSchedule.Item.Menu"/>, or <see cref="MenuDropIn"/> for I Have to Cancel; null when the member can't change it.</param>
	/// <param name="Title">The booking's title, for the drop-in confirm.</param>
	/// <param name="Series">A repeating booking, for the staff menu.</param>
	/// <param name="Site">The site's short name, "Indoor".</param>
	/// <param name="Path">Court Availability at the booking's site and date, app-relative.</param>
	/// <param name="Repeats">A series' later dates folded into this row, "Weekly, 6 more"; null for none.</param>
	public sealed record Mine( int BookingId, string Type, string When, string Time, string Courts, string? Instructor, IReadOnlyList<string> Players, bool BallMachine, string? Menu, bool CancelCounts, string Say, string Title, bool Series, string Site, string Path, string? Repeats );

	/// <param name="Sites">Shows the Site column.</param>
	/// <param name="Folds">The heading gets a chevron that folds the list back into its site tab.</param>
	public sealed record MineTable( IReadOnlyList<Mine> Rows, bool Sites, bool Folds );

	/// <summary>Court Availability folds My Bookings into a site tab of its own from this many rows.</summary>
	public const int TabRows = 3;

	/// <returns>The member's upcoming reservations, drop-in classes and private lessons at <paramref name="sites"/> that haven't ended, soonest first, each series as its next date only.</returns>
	/// <param name="current">The site whose page shows the list: other sites' rows get no menu, as the booking dialog belongs to this one.</param>
	/// <param name="memberId">Null for staff who aren't members, who see only what they instruct.</param>
	/// <param name="staff">Staff who are also members: rows get the staff menu, or none on a drop-in class or without <paramref name="staffEdits"/>.</param>
	/// <param name="instructor">A pro's name: private lessons and birthday parties with them as instructor are listed too.</param>
	public static async Task<IReadOnlyList<Mine>> MineAsync( RtcDbContext db, IReadOnlyList<Site> sites, int current, int? memberId, DateTime now, bool staff = false, bool staffEdits = false, string? instructor = null )
	{
		var today = DateOnly.FromDateTime( now );
		var time = TimeOnly.FromDateTime( now );
		var siteIds = sites.Select( s => s.Id ).ToList();

		var bookings = await BookingParts.WithParts( db ).Include( b => b.SiteProgram ).Include( b => b.Series ).AsNoTracking()
			.Where( b => siteIds.Contains( b.SiteId ) && !b.MovedInside && ( b.Date > today || b.Date == today && b.End > time )
				&& ( ( b.Type == BookingType.Reservation || b.Type == BookingType.PrivateLesson || b.Type == BookingType.BirthdayParty || b.Type == BookingType.Program && b.SiteProgram != null && b.SiteProgram.RecordDropInNames )
						&& memberId != null && ( b.CreatedByMemberId == memberId || b.Players.Any( p => p.MemberId == memberId ) )
					|| instructor != null && ( b.Type == BookingType.PrivateLesson || b.Type == BookingType.BirthdayParty ) && b.Instructor == instructor ) )
			.OrderBy( b => b.Date ).ThenBy( b => b.Start ).ThenBy( b => b.Id )
			.ToListAsync();

		var nexts = bookings
			.GroupBy( b => b.SeriesId is { } seriesId ? ( seriesId, 0 ) : ( 0, b.Id ) )
			.Select( g => ( Booking: g.First(), More: g.Count() - 1 ) );

		return [ .. nexts.Select( next =>
		{
			var b = next.Booking;
			var site = sites.Single( s => s.Id == b.SiteId );
			var open = NotStarted( b.Date, b.Start, now );
			var me = b.Players.FirstOrDefault( p => p.MemberId == memberId );
			var range = OpenTimes.Range( b.Start.Hour * 60 + b.Start.Minute, b.End.Hour * 60 + b.End.Minute );
			var courts = $"Court {string.Join( ", ", b.Segments.Select( s => s.Court.Number ).Distinct().Order() )}";
			var title = BookingSave.Title( b );
			var others = b.Players.Where( p => p.MemberId != memberId ).OrderBy( p => p.Sort ).Select( p => $"{p.Member.FirstName} {p.Member.LastName}" ).ToList();
			var teaching = instructor is not null && b.Instructor == instructor;

			var (type, menu, counts) = b.Type switch
			{
				BookingType.Reservation => ( "Reservation",
					!open ? null : b.CreatedByMemberId == memberId ? MenuOwn : b.Players.Count >= GroupPlayers ? MenuGroup : MenuShared,
					MemberBooking.CancelCounts( MemberBooking.OnlineAt( b ), b.Date, b.Start, now ) ),
				BookingType.Program => ( title, open && me is not null ? MenuDropIn : null, MemberBooking.CancelCounts( me?.MemberAddedAt, b.Date, b.Start, now ) ),
				BookingType.BirthdayParty => ( "Birthday Party", (string?)null, false ),
				_ => ( "Private", (string?)null, false )
			};
			if ( staff ) menu = staffEdits && b.Type != BookingType.Program ? MenuStaff : null;
			if ( b.SiteId != current ) menu = null;

			return new Mine( b.Id, type, b.Date.ToString( "ddd, MMM d", CultureInfo.InvariantCulture ), range, courts, teaching ? null : string.IsNullOrWhiteSpace( b.Instructor ) ? null : b.Instructor, b.Type == BookingType.Reservation || teaching ? others : [], b.Type == BookingType.Reservation && b.BallMachine, menu, counts, BookingSave.Say( b ), title, b.SeriesId is not null,
				Shared.PublicLayout.ShortName( site ), WeekStrip.Path( site.Code, b.Date, today ), Repeats( b.Series, next.More ) );
		} ) ];
	}

	/// <returns>"Weekly, 6 more", "Every 2 weeks, 3 more"; null with no later dates.</returns>
	private static string? Repeats( BookingSeries? series, int more )
	{
		if ( series is null || more == 0 ) return null;

		var every = series.Interval == 1 ? series.Frequency.ToString()
			: $"Every {series.Interval} {( series.Frequency == RepeatFrequency.Weekly ? "weeks" : "months" )}";

		return $"{every}, {more} more";
	}

	public const string MenuDropIn = "dropin";
	public const string MenuStaff = "staff";
	public const string MenuOwn = "own";
	public const string MenuShared = "shared";
	public const string MenuGroup = "group";

	/// <summary>Players on a reservation, the member included, from which a player who didn't make it may take just themselves off.</summary>
	public const int GroupPlayers = 3;

	public const string AttendJoin = "join";
	public const string AttendLeave = "leave";
	public const string AttendFull = "full";
}
