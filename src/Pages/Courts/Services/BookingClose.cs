using System.Globalization;
using System.Text;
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
	public sealed record Effect( Booking Booking, string Say, string Where, Outcome Outcome, int Start, int End, IReadOnlyList<(BookingSegment Segment, int Start, int End)> Keep, IReadOnlyList<int> Lost );

	/// <param name="Email">Null when the player has none, so staff call them.</param>
	public sealed record Player( string Name, string? Email );

	/// <summary>What Save's confirm lists and Booking Saved repeats.</summary>
	/// <param name="Affected">"Reservation, Court 4, 4pm-5pm: cancelled", one per booking.</param>
	/// <param name="Players">Each cancelled or changed Reservation's players, once each.</param>
	/// <param name="Groups">The PCT bookings' group names; a booking with No Group is only under <paramref name="Affected"/>.</param>
	/// <param name="Pros">The instructors of the Private Lessons changed.</param>
	/// <param name="Classes">The Class / Program bookings cancelled.</param>
	public sealed record Closing( IReadOnlyList<string> Affected, IReadOnlyList<Player> Players, IReadOnlyList<string> Groups, IReadOnlyList<string> Pros, IReadOnlyList<string> Classes );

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

		return [ .. bookings.Select( b => Plan( b, start, end, courts ) ).OfType<Effect>() ];
	}

	/// <returns>Wholly inside the window, cancelled; over one end, shortened; through the whole window, cancelled, since a booking can't be split in two. A booking on several courts at once only gives up the closed ones.</returns>
	private static Effect? Plan( Booking booking, int start, int end, IReadOnlyList<int> courts )
	{
		var say = BookingSave.Say( booking );
		var segments = booking.Segments.Select( s => ( Segment: s, Court: s.Court.Number, Start: Minutes( s.Start ), End: Minutes( s.End ) ) ).ToList();
		bool Hit( (BookingSegment Segment, int Court, int Start, int End) s ) => courts.Contains( s.Court ) && s.Start < end && s.End > start;

		var hit = segments.Where( Hit ).ToList();
		if ( hit.Count == 0 ) return null;

		var bookingStart = Minutes( booking.Start );
		var bookingEnd = Minutes( booking.End );
		var first = segments.Where( s => s.Start == bookingStart ).Select( s => s.Court ).Distinct().Order().ToList();
		var where = $"{CourtsSay( first )}, {OpenTimes.Range( bookingStart, bookingEnd )}";
		Effect Cancel() => new( booking, say, where, Outcome.Cancelled, bookingStart, bookingEnd, [], [] );

		if ( segments.Select( s => ( s.Start, s.End ) ).Distinct().Count() == 1 && segments.Any( s => !Hit( s ) ) )
		{
			return new Effect( booking, say, where, Outcome.LosesCourts, bookingStart, bookingEnd, [ .. segments.Where( s => !Hit( s ) ).Select( s => ( s.Segment, s.Start, s.End ) ) ], [ .. hit.Select( s => s.Court ).Distinct().Order() ] );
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

		return new Effect( booking, say, where, Outcome.Shortened, times[ 0 ].Start, times[ ^1 ].End, keep, [] );
	}

	public static Closing Describe( IReadOnlyList<Effect> effects )
	{
		var affected = effects.Select( e => $"{e.Say}: {e.Outcome switch
		{
			Outcome.Cancelled => "cancelled",
			Outcome.Shortened => $"shortened to {OpenTimes.Range( e.Start, e.End )}",
			_ => $"loses {CourtsSay( e.Lost )}"
		}}" ).ToList();

		var players = effects
			.Where( e => e.Booking.Type == BookingType.Reservation )
			.SelectMany( e => e.Booking.Players.OrderBy( p => p.Sort ) )
			.DistinctBy( p => p.MemberId )
			.Select( p => new Player( p.Name, string.IsNullOrWhiteSpace( p.Member.Email ) ? null : p.Member.Email.Trim() ) )
			.ToList();

		return new Closing(
			affected,
			players,
			[ .. effects.Where( e => e.Booking.Type == BookingType.Pct && e.Booking.PctGroup is not null ).Select( e => e.Booking.PctGroup!.Name ).Distinct() ],
			[ .. effects.Where( e => e.Booking.Type == BookingType.PrivateLesson && !string.IsNullOrWhiteSpace( e.Booking.Instructor ) ).Select( e => e.Booking.Instructor! ).Distinct() ],
			[ .. effects.Where( e => e.Booking.Type == BookingType.Program && e.Outcome == Outcome.Cancelled ).Select( e => BookingSave.ProgramTitle( e.Booking.ProgramName, e.Booking.ProgramLevel ) ?? "Class" ).Distinct() ]
		);
	}

	/// <summary>Frees the closed half hours: deletes each booking wholly closed over, with its audit row, and trims the rest. Saves once so the Closed booking's slots can be added next.</summary>
	/// <param name="reason">The Closed booking's reason, the closure's name on the audit rows.</param>
	public static async Task ApplyAsync( RtcDbContext db, IReadOnlyList<Effect> effects, string staff, string account, string reason, DateTime now )
	{
		var deleted = effects.Where( e => e.Outcome == Outcome.Cancelled ).Select( e => e.Booking ).ToList();
		foreach ( var booking in deleted ) db.BookingAudits.Add( BookingAudits.Deleted( booking, account, now, reason, byClosure: true ) );
		await BookingAudits.RemoveAsync( db, deleted );

		foreach ( var effect in effects.Where( e => e.Outcome != Outcome.Cancelled ) )
		{
			var booking = effect.Booking;
			var charges = BookingAudits.ChargesOf( booking );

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
			if ( BookingAudits.ChargeReduced( charges, booking, account, now, reason, byClosure: true ) is { } reduced ) db.BookingAudits.Add( reduced );
		}

		await db.SaveChangesAsync();

		foreach ( var effect in effects.Where( e => e.Outcome != Outcome.Cancelled ) )
		{
			foreach ( var segment in effect.Booking.Segments ) segment.FillSlots( effect.Booking.Date );

		}
	}

	/// <returns>Booking Saved's facts for a closing: what changed and who staff still need to tell.</returns>
	public static IEnumerable<BookingSave.Fact> Facts( Closing closing )
	{
		if ( closing.Affected.Count > 0 ) yield return new BookingSave.Fact( "Bookings Changed", closing.Affected );

		var emailed = closing.Players.Where( p => p.Email is not null ).Select( p => p.Name ).ToList();
		var call = closing.Players.Where( p => p.Email is null ).Select( p => p.Name ).ToList();

		if ( emailed.Count > 0 ) yield return new BookingSave.Fact( "Emailed", [ string.Join( ", ", emailed ) ] );
		if ( call.Count > 0 ) yield return new BookingSave.Fact( "Call (No Email)", [ string.Join( ", ", call ) ] );
		if ( closing.Groups.Count > 0 ) yield return new BookingSave.Fact( "PCT Groups to Tell", [ string.Join( ", ", closing.Groups ) ] );
		if ( closing.Pros.Count > 0 ) yield return new BookingSave.Fact( "Pros to Tell", [ $"Let {And( closing.Pros )} know the court is closed." ] );
		if ( closing.Classes.Count > 0 ) yield return new BookingSave.Fact( "Classes Cancelled", [ $"The following classes were cancelled: {string.Join( ", ", closing.Classes )}." ] );
	}

	/// <param name="To">The player's email.</param>
	public sealed record Letter( string To, string Subject, string Body );

	/// <returns>A plain-text email to each cancelled or changed Reservation's players who have an email. Built before <see cref="ApplyAsync"/>, which deletes the cancelled bookings' players.</returns>
	/// <param name="courts">The courts closed.</param>
	public static IReadOnlyList<Letter> Letters( Site site, DateOnly date, int start, int end, IReadOnlyList<int> courts, string reason, IReadOnlyList<Effect> effects )
	{
		var day = date.ToString( "dddd, MMMM d", CultureInfo.InvariantCulture );
		var letters = new List<Letter>();

		foreach ( var effect in effects.Where( e => e.Booking.Type == BookingType.Reservation ) )
		{
			var what = effect.Outcome switch
			{
				Outcome.Cancelled => "was cancelled",
				Outcome.Shortened => $"was shortened to {OpenTimes.Range( effect.Start, effect.End )}",
				_ => $"no longer includes {CourtsSay( effect.Lost )}"
			};

			foreach ( var player in effect.Booking.Players.OrderBy( p => p.Sort ).Where( p => !string.IsNullOrWhiteSpace( p.Member.Email ) ).DistinctBy( p => p.MemberId ) )
			{
				var body = new StringBuilder()
					.AppendLine( $"Hi {player.Member.FirstName}," )
					.AppendLine()
					.AppendLine( $"{CourtsSay( courts )} at the {site.Name} {( courts.Count == 1 ? "is" : "are" )} closed {day}, {OpenTimes.Range( start, end )}: {reason}." )
					.AppendLine()
					.AppendLine( $"Your reservation ({effect.Where}) {what}." )
					.AppendLine()
					.AppendLine( string.IsNullOrWhiteSpace( site.Phone ) ? "We're sorry for the trouble." : $"We're sorry for the trouble. To book another time, call us at {site.Phone}." )
					.AppendLine()
					.AppendLine( Shared.PublicLayout.ClubName );

				var subject = effect.Outcome == Outcome.Cancelled ? $"Court reservation cancelled: {day}" : $"Court reservation changed: {day}";

				letters.Add( new Letter( player.Member.Email!.Trim(), subject, body.ToString() ) );
			}
		}

		return letters;
	}

	public static async Task SendAsync( IEmailSender email, IReadOnlyList<Letter> letters )
	{
		foreach ( var letter in letters ) await email.SendAsync( letter.To, letter.Subject, letter.Body, CancellationToken.None );
	}

	/// <returns>Who the desk tells about a booking it can't keep: each player with a phone or email ("Pat Quinlan 507-555-0100"), "PCT group Monday 3.5s", "Tell John Kauss"; empty when there's nobody. Needs <see cref="BookingParts.WithParts"/>.</returns>
	public static IReadOnlyList<string> Tell( Booking booking ) => booking.Type switch
	{
		BookingType.Pct when booking.PctGroup is not null => [ $"PCT group {booking.PctGroup.Name}" ],
		BookingType.PrivateLesson when !string.IsNullOrWhiteSpace( booking.Instructor ) => [ $"Tell {booking.Instructor}" ],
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

	private static string And( IReadOnlyList<string> names ) => names.Count == 1 ? names[ 0 ] : $"{string.Join( ", ", names.Take( names.Count - 1 ) )} and {names[ ^1 ]}";

	private static TimeOnly Time( int minutes ) => new( minutes / 60 % 24, minutes % 60 );

	private static int Minutes( TimeOnly time ) => time.Hour * 60 + time.Minute;
}
