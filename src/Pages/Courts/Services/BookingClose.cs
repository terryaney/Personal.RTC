using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Courts;

/// <summary>A Closed booking over existing bookings: each one it covers is cancelled or shortened, staff confirm who to tell, and Reservation players are emailed (RTC-04 "Closed over existing bookings").</summary>
public static class BookingClose
{
	public enum Outcome { Cancelled, Shortened, LosesCourts }

	/// <param name="Where">"Court 4, 4pm-5pm": its courts and time before closing.</param>
	/// <param name="Start">The booking's start after the change, minutes after midnight; its old start when cancelled.</param>
	/// <param name="Keep">The segments left, with their new times; empty when cancelled.</param>
	/// <param name="Lost">The courts a booking on several courts at once gives up.</param>
	/// <param name="Title">"Reservation", "Hanson Group", or a class's short name.</param>
	/// <param name="Split">Lost courts still open before or after the closure: each becomes its own booking for that time.</param>
	public sealed record Effect( Booking Booking, string Say, string Where, Outcome Outcome, int Start, int End, IReadOnlyList<(BookingSegment Segment, int Start, int End)> Keep, IReadOnlyList<int> Lost, string Title = "", IReadOnlyList<Piece>? Split = null );

	/// <param name="Start">Minutes after midnight.</param>
	public sealed record Piece( IReadOnlyList<BookingSegment> Segments, int Start, int End );

	/// <param name="Say">"Reservation, Court 4, 4pm-5pm".</param>
	/// <param name="Action">"cancelled", "now 4pm-4:30pm", "lost Court 2" or "lost Court 2 10am-11am".</param>
	public sealed record Affected( string Say, string Action );

	/// <param name="Email">Null when the player has none, so staff call them.</param>
	/// <param name="Phone">Null when the player has none.</param>
	/// <param name="Booking">"Reservation 11am-12:30pm": the booking's type and time before the closure.</param>
	public sealed record Player( string Name, string? Email, string? Phone, string Booking );

	/// <summary>What Save's confirm lists and Booking Saved repeats.</summary>
	/// <param name="Affected">One per booking.</param>
	/// <param name="Players">Each cancelled or changed Reservation's and Private Lesson's players, once each: the ones the closure emails.</param>
	/// <param name="Classes">A Class / Program booking is among <paramref name="Affected"/>.</param>
	public sealed record Closing( IReadOnlyList<Affected> Affected, IReadOnlyList<Player> Players, bool Classes );

	/// <returns>Every booking at the site that day holding one of <paramref name="courts"/> between <paramref name="start"/> and <paramref name="end"/>, with what closing does to it; tracked for a save.</returns>
	/// <param name="except">The Closed booking being edited.</param>
	public static async Task<IReadOnlyList<Effect>> FindAsync( RtcDbContext db, int siteId, DateOnly date, int start, int end, IReadOnlyList<int> courts, int? except )
	{
		var from = Time( start );
		var to = Time( end );

		var ids = await db.BookingSegments
			.Where( s => s.Booking.SiteId == siteId && s.Booking.Date == date && !s.Booking.MovedInside && s.BookingId != except
				&& courts.Contains( s.Court.Number ) && s.Start < to && s.End > from )
			.Select( s => s.BookingId )
			.Distinct()
			.ToListAsync();

		if ( ids.Count == 0 ) return [];

		var bookings = await BookingParts.WithParts( db ).Where( b => ids.Contains( b.Id ) ).OrderBy( b => b.Start ).ToListAsync();
		var names = bookings.Any( b => b.Type == BookingType.Program ) ? await ProgramNames.LoadAsync( db, siteId ) : null;

		return [ .. bookings.Select( b => Plan( b, start, end, courts, names ) ).OfType<Effect>() ];
	}

	/// <returns>Wholly inside the window, cancelled; over one end, shortened; through the whole window, cancelled, since a booking can't be split in two. A booking on several courts at once only gives up the closed ones, and a closed court still open before or after the closure is split off as its own booking.</returns>
	private static Effect? Plan( Booking booking, int start, int end, IReadOnlyList<int> courts, ProgramNames? names )
	{
		var title = booking.Type == BookingType.Program && names?.For( ProgramNames.Of( booking ) ).BookingTitle is { } program ? program
			: booking.Type == BookingType.PrivateLesson && !string.IsNullOrWhiteSpace( booking.Instructor ) ? $"Private Lesson with {booking.Instructor.Trim()}"
			: BookingSave.Title( booking );
		var segments = booking.Segments.Select( s => ( Segment: s, Court: s.Court.Number, Start: Minutes( s.Start ), End: Minutes( s.End ) ) ).ToList();
		bool Hit( (BookingSegment Segment, int Court, int Start, int End) s ) => courts.Contains( s.Court ) && s.Start < end && s.End > start;

		var hit = segments.Where( Hit ).ToList();
		if ( hit.Count == 0 ) return null;

		var bookingStart = Minutes( booking.Start );
		var bookingEnd = Minutes( booking.End );
		var first = segments.Where( s => s.Start == bookingStart ).Select( s => s.Court ).Distinct().Order().ToList();
		var where = $"{CourtsSay( first )}, {OpenTimes.Range( bookingStart, bookingEnd )}";
		var say = $"{title}, {where}";
		Effect Cancel() => new( booking, say, where, Outcome.Cancelled, bookingStart, bookingEnd, [], [], title );

		if ( segments.Select( s => ( s.Start, s.End ) ).Distinct().Count() == 1 && segments.Any( s => !Hit( s ) ) )
		{
			var before = start > bookingStart && end >= bookingEnd;
			var after = end < bookingEnd && start <= bookingStart;
			List<Piece> split = before || after
				? [ new Piece( [ .. hit.Select( s => s.Segment ) ], before ? bookingStart : end, before ? start : bookingEnd ) ]
				: [];

			return new Effect( booking, say, where, Outcome.LosesCourts, bookingStart, bookingEnd, [ .. segments.Where( s => !Hit( s ) ).Select( s => ( s.Segment, s.Start, s.End ) ) ], [ .. hit.Select( s => s.Court ).Distinct().Order() ], title, split );
		}

		var keep = new List<(BookingSegment Segment, int Start, int End)>();

		foreach ( var s in segments )
		{
			if ( !Hit( s ) ) keep.Add( ( s.Segment, s.Start, s.End ) );
			else if ( s.Start < start && s.End > end ) return Cancel();
			else if ( s.Start < start ) keep.Add( ( s.Segment, s.Start, start ) );
			else if ( s.End > end ) keep.Add( ( s.Segment, end, s.End ) );
		}

		var times = keep.Select( k => ( k.Start, k.End ) ).Distinct().OrderBy( t => t.Start ).ToList();
		if ( times.Count == 0 || times.Zip( times.Skip( 1 ) ).Any( p => p.First.End != p.Second.Start ) ) return Cancel();

		return new Effect( booking, say, where, Outcome.Shortened, times[ 0 ].Start, times[ ^1 ].End, keep, [], title );
	}

	public static Closing Describe( IReadOnlyList<Effect> effects )
	{
		var affected = effects.Select( e => new Affected( e.Say, e.Outcome switch
		{
			Outcome.Cancelled => "cancelled",
			Outcome.Shortened => $"now {OpenTimes.Range( e.Start, e.End )}",
			_ when e.Split is [ var piece ] => $"lost {CourtsSay( e.Lost )} {OpenTimes.Range( piece.Start == e.Start ? piece.End : e.Start, piece.Start == e.Start ? e.End : piece.Start )}",
			_ => $"lost {CourtsSay( e.Lost )}"
		} ) ).ToList();

		var players = effects
			.Where( e => e.Booking.Type is BookingType.Reservation or BookingType.PrivateLesson or BookingType.BirthdayParty )
			.SelectMany( e => e.Booking.Players.OrderBy( p => p.Sort ).DistinctBy( p => p.MemberId ).Select( p => new Player(
				p.Name,
				string.IsNullOrWhiteSpace( p.Member.Email ) ? null : p.Member.Email.Trim(),
				string.IsNullOrWhiteSpace( p.Member.Phone ) ? null : p.Member.Phone.Trim(),
				$"{BookingSave.TypeName( e.Booking.Type )} {OpenTimes.Range( Minutes( e.Booking.Start ), Minutes( e.Booking.End ) )}" ) ) )
			.ToList();

		return new Closing( affected, players, effects.Any( e => e.Booking.Type == BookingType.Program ) );
	}

	/// <summary>Frees the closed half hours: deletes each booking wholly closed over, with its audit row, trims the rest, and adds each split-off booking. Saves so the Closed booking's slots can be added next.</summary>
	/// <param name="reason">The Closed booking's reason, the closure's name on the audit rows.</param>
	/// <returns>The split-off bookings, saved.</returns>
	public static async Task<IReadOnlyList<Booking>> ApplyAsync( RtcDbContext db, IReadOnlyList<Effect> effects, string staff, string account, string reason, DateTime now )
	{
		var deleted = effects.Where( e => e.Outcome == Outcome.Cancelled ).Select( e => e.Booking ).ToList();
		foreach ( var booking in deleted ) db.BookingAudits.Add( BookingAudits.Deleted( booking, account, now, reason, byClosure: true ) );
		await BookingAudits.RemoveAsync( db, deleted );

		foreach ( var effect in effects.Where( e => e.Outcome != Outcome.Cancelled ) )
		{
			var booking = effect.Booking;
			var before = BookingAudits.Take( booking );

			db.BookingSlots.RemoveRange( booking.Segments.SelectMany( s => s.Slots ) );
			booking.UpdatedBy = staff;
			booking.UpdatedAt = now;

			foreach ( var gone in booking.Segments.Where( s => !effect.Keep.Any( k => k.Segment == s ) ).ToList() )
			{
				booking.Segments.Remove( gone );
				db.BookingSegments.Remove( gone );
			}

			foreach ( var (segment, start, end) in effect.Keep )
			{
				segment.Start = Time( start );
				segment.End = Time( end );
			}

			booking.Start = Time( effect.Start );
			booking.End = Time( effect.End );
			BookingAudits.AddChanged( db, before, booking, account, now, reason, byClosure: true );
		}

		await db.SaveChangesAsync();

		foreach ( var effect in effects.Where( e => e.Outcome != Outcome.Cancelled ) )
		{
			foreach ( var segment in effect.Booking.Segments ) segment.FillSlots( effect.Booking.Date );
		}

		var splits = effects.SelectMany( e => ( e.Split ?? [] ).Select( piece => SplitOff( e.Booking, piece, staff, now ) ) ).ToList();
		if ( splits.Count == 0 ) return [];

		db.Bookings.AddRange( splits );
		foreach ( var split in splits ) db.BookingAudits.Add( BookingAudits.Created( [ split ], account, now, reason, byClosure: true ) );
		await db.SaveChangesAsync();

		return splits;
	}

	/// <summary>A lost court's open time as its own one-off booking: the same type, group, class, pro and players. A guest's fee is charged on the original only, and the ball machine stays with it.</summary>
	private static Booking SplitOff( Booking booking, Piece piece, string staff, DateTime now )
	{
		var split = new Booking
		{
			SiteId = booking.SiteId,
			Date = booking.Date,
			Start = Time( piece.Start ),
			End = Time( piece.End ),
			Type = booking.Type,
			PctGroupId = booking.PctGroupId,
			PctGroup = booking.PctGroup,
			SiteProgramId = booking.SiteProgramId,
			SiteProgram = booking.SiteProgram,
			ProgramLevelKey = booking.ProgramLevelKey,
			ProgramScheduleKey = booking.ProgramScheduleKey,
			ProgramSpecialKey = booking.ProgramSpecialKey,
			EventId = booking.EventId,
			ProgramName = booking.ProgramName,
			ProgramSchedule = booking.ProgramSchedule,
			ProgramLevel = booking.ProgramLevel,
			ProgramSpecial = booking.ProgramSpecial,
			CourtDisplay = booking.CourtDisplay,
			Instructor = booking.Instructor,
			Reason = booking.Reason,
			BringingGuest = booking.BringingGuest,
			Notes = booking.Notes,
			Status = booking.Status,
			CreatedByMemberId = booking.CreatedByMemberId,
			CreatedBy = staff,
			CreatedAt = now,
			Players = [ .. booking.Players.Select( p => new BookingPlayer
			{
				MemberId = p.MemberId,
				Member = p.Member,
				Name = p.Name,
				IsMember = p.IsMember,
				GuestFeeWaived = p.GuestFeeWaived,
				GuestFeeCents = p.IsMember ? p.GuestFeeCents : 0,
				PaidBy = p.PaidBy,
				PaidByMemberId = p.PaidByMemberId,
				CourtRateId = p.CourtRateId,
				CourtRate = p.CourtRate,
				RateCents = p.RateCents,
				Sort = p.Sort,
				MemberAddedAt = p.MemberAddedAt
			} ) ],
			Segments = [ .. piece.Segments.Select( s => new BookingSegment { CourtId = s.CourtId, Court = s.Court, Start = Time( piece.Start ), End = Time( piece.End ) } ) ]
		};

		foreach ( var segment in split.Segments ) segment.FillSlots( split.Date );

		return split;
	}

	/// <returns>Booking Saved's facts for a closing: what changed; players without email are under No Email Sent.</returns>
	public static IEnumerable<BookingSave.Fact> Facts( Closing closing )
	{
		if ( closing.Affected.Count > 0 ) yield return new BookingSave.Fact( "Bookings Changed", [ .. closing.Affected.Select( a => $"{a.Say}: {a.Action}" ) ] );
	}

	/// <returns>Who the desk tells about a booking it can't keep: each player with a phone or email ("Pat Quinlan 507-555-0100"), "PCT group Monday 3.5s", "Tell John Kauss"; empty when there's nobody. Needs <see cref="BookingParts.WithParts"/>.</returns>
	public static IReadOnlyList<string> Tell( Booking booking ) => booking.Type switch
	{
		BookingType.Pct when booking.PctGroup is not null => [ $"PCT group {booking.PctGroup.Name}" ],
		BookingType.PrivateLesson or BookingType.BirthdayParty when !string.IsNullOrWhiteSpace( booking.Instructor ) => [ $"Tell {booking.Instructor}" ],
		BookingType.Program => [ "Tell its pro and players" ],
		_ => [ .. booking.Players
			.OrderBy( p => p.Sort )
			.DistinctBy( p => p.MemberId )
			.Select( p => string.Join( " · ", new[] { p.Name, p.Member.Phone ?? p.Member.Email }.Where( part => !string.IsNullOrWhiteSpace( part ) ) ) ) ]
	};

	/// <returns>"Court 4", "Courts 5 and 6", "Courts 1, 2 and 3".</returns>
	public static string CourtsSay( IReadOnlyList<int> courts ) => courts.Count == 1
		? $"Court {courts[ 0 ]}"
		: $"Courts {string.Join( ", ", courts.Take( courts.Count - 1 ) )} and {courts[ ^1 ]}";


	private static TimeOnly Time( int minutes ) => new( minutes / 60 % 24, minutes % 60 );

	private static int Minutes( TimeOnly time ) => time.Hour * 60 + time.Minute;
}
