using System.Globalization;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Courts;

/// <summary>
/// Release Part of Reservation on a Class / Program booking (RTC-04): staff free half hours from the booking's outer edges, a court's top or bottom
/// or a whole court at the left or right, never the middle and never all of it, saved through <see cref="BookingSave.SaveAsync"/> on this date only.
/// </summary>
public static class BookingRelease
{
	/// <param name="Start">Minutes after midnight.</param>
	public sealed record Part( int Court, int Start, int End );

	/// <param name="Courts">The slice's columns: every court from the booking's first to its last in the site's order, booked or not.</param>
	/// <param name="When">"Tuesday, January 12".</param>
	public sealed record Slice( int BookingId, string When, bool Series, int Start, int End, IReadOnlyList<int> Courts, IReadOnlyList<Part> Parts );

	/// <param name="Start">A half hour's start, minutes after midnight.</param>
	public sealed record Cell( int Court, int Start );

	/// <param name="Reason">Kept on the audit row after "Released part of the reservation"; blank for none.</param>
	public sealed record Input( int BookingId, IReadOnlyList<Cell> Released, string? Reason );

	/// <summary>Exactly one is set.</summary>
	public sealed record Opened( Slice? Slice, string? Problem );

	/// <param name="Message">"Released Court 5 8pm-9pm; Court 3 7pm-7:30pm."</param>
	public sealed record Result( string? Problem, string? Message );

	public const string AllOfIt = "That would release all of it. To free every court, use Cancel Booking instead.";
	public const string MiddleCourt = "A middle court can't be released while courts on both sides stay. Release from the leftmost or rightmost court.";
	public const string MiddleTime = "Release from an outer edge: the top or bottom of a court's time, never the middle.";

	/// <param name="admin">Admin releases on any day; other staff as far back as they change any booking (<see cref="BookingDialog.CanChange"/>), ended or not.</param>
	/// <returns>Null when there's no such Class / Program booking.</returns>
	public static async Task<Opened?> LoadAsync( RtcDbContext db, Site site, int bookingId, DateTime now, bool admin )
	{
		var booking = await BookingParts.WithParts( db ).AsNoTracking().SingleOrDefaultAsync( b => b.Id == bookingId && b.SiteId == site.Id && b.Type == BookingType.Program );
		if ( booking is null ) return null;
		if ( !BookingDialog.CanChange( booking.Date, now, admin ) ) return new( null, BookingSave.PastLimit( "release part of a booking on" ) );

		var day = await CourtDay.LoadAsync( db, site, booking.Date );
		var parts = Parts( booking );
		var columns = Columns( day.Courts, parts.Select( p => p.Court ).Distinct() );

		return new( new Slice( booking.Id, booking.Date.ToString( "dddd, MMMM d", CultureInfo.InvariantCulture ), booking.SeriesId is not null,
			parts.Min( p => p.Start ), parts.Max( p => p.End ), columns, parts ), null );
	}

	public static async Task<Result> ReleaseAsync( RtcDbContext db, EmailOutbox email, Site site, Input input, string staff, DateTime now, bool admin, string account )
	{
		var booking = await BookingParts.WithParts( db ).AsNoTracking().SingleOrDefaultAsync( b => b.Id == input.BookingId && b.SiteId == site.Id );
		if ( booking is null ) return new( "This booking was deleted meanwhile. The schedule shows what's booked now.", null );
		if ( booking.Type != BookingType.Program ) return new( "Only a Class / Program booking can release part of its time.", null );

		var day = await CourtDay.LoadAsync( db, site, booking.Date );
		var held = Parts( booking ).GroupBy( p => p.Court ).ToDictionary( g => g.Key, g => g.SelectMany( p => Slots( p.Start, p.End ) ).Order().ToList() );
		var released = input.Released.Distinct().ToList();
		if ( released.Count == 0 ) return new( "Mark at least one half hour to release.", null );
		if ( released.Any( c => !held.TryGetValue( c.Court, out var slots ) || !slots.Contains( c.Start ) ) ) return new( "The booking changed meanwhile. Close this and open Release Part of Reservation again.", null );

		var remaining = held.ToDictionary( h => h.Key, h => h.Value.Where( s => !released.Contains( new Cell( h.Key, s ) ) ).ToList() );
		if ( Problem( remaining, Columns( day.Courts, held.Keys ) ) is { } problem ) return new( problem, null );

		var spans = remaining.Where( r => r.Value.Count > 0 ).Select( r => new Part( r.Key, r.Value.Min(), r.Value.Max() + CourtDay.SlotMinutes ) ).ToList();
		var start = spans.Min( s => s.Start );
		var end = spans.Max( s => s.End );
		var rows = new List<BookingSave.SegmentInput>();
		foreach ( var at in spans.Select( s => s.Start ).Concat( spans.Select( s => s.End ) ).Where( t => t < end ).Distinct().Order() )
		{
			var courts = spans.Where( s => s.Start <= at && s.End > at ).Select( s => s.Court ).Order().ToList();
			if ( rows.Count == 0 || !rows[ ^1 ].Courts.SequenceEqual( courts ) ) rows.Add( new BookingSave.SegmentInput( at, courts ) );
		}

		var reason = string.IsNullOrWhiteSpace( input.Reason ) ? null : input.Reason.Trim();
		if ( reason?.Length > BookingSave.ReasonLimit ) return new( $"Keep the reason to {BookingSave.ReasonLimit} characters.", null );

		var save = new BookingSave.Input(
			booking.Date.ToString( "yyyy-MM-dd" ), start, end, booking.Type.ToString(), rows, [], false, null,
			booking.ProgramName, booking.Instructor, booking.Reason, booking.Notes, Confirmed: true, booking.Id, Scope: "one",
			ProgramId: booking.SiteProgramId, ScheduleKey: booking.ProgramScheduleKey, LevelKey: booking.ProgramLevelKey, EventId: booking.EventId,
			CourtDisplay: booking.CourtDisplay, SpecialKey: booking.ProgramSpecialKey );

		var saved = await BookingSave.SaveAsync( db, email, site, save, staff, now, admin, account,
			auditReason: reason is null ? "Released part of the reservation" : $"Released part of the reservation: {reason}" );
		if ( saved.Problem is { } failed ) return new( failed.Message, null );
		if ( saved.Saved is null ) return new( "The booking couldn't be saved as released. Open it to check its courts.", null );

		return new( null, $"Released {Describe( released )}." );
	}

	/// <returns>Why <paramref name="remaining"/> can't be what's left: nothing left, an emptied court between kept ones, or a gap in a court's time or the booking's; null when it can.</returns>
	/// <param name="columns">The booking's courts in the site's order.</param>
	internal static string? Problem( IReadOnlyDictionary<int, List<int>> remaining, IReadOnlyList<int> columns )
	{
		var kept = columns.Where( c => remaining.TryGetValue( c, out var slots ) && slots.Count > 0 ).ToList();
		if ( kept.Count == 0 ) return AllOfIt;

		var booked = columns.Where( remaining.ContainsKey ).ToList();
		if ( booked.IndexOf( kept[ ^1 ] ) - booked.IndexOf( kept[ 0 ] ) + 1 != kept.Count ) return MiddleCourt;

		static bool Gap( IEnumerable<int> slots )
		{
			var list = slots.Distinct().Order().ToList();
			return list.Where( ( s, i ) => i > 0 && s - list[ i - 1 ] != CourtDay.SlotMinutes ).Any();
		}

		return kept.Any( c => Gap( remaining[ c ] ) ) || Gap( kept.SelectMany( c => remaining[ c ] ) ) ? MiddleTime : null;
	}

	/// <returns>Each court's stretches, touching ones joined.</returns>
	private static List<Part> Parts( Booking booking )
	{
		var parts = new List<Part>();
		foreach ( var s in booking.Segments.OrderBy( s => s.Court.Number ).ThenBy( s => s.Start ) )
		{
			if ( parts.Count > 0 && parts[ ^1 ].Court == s.Court.Number && parts[ ^1 ].End == Minutes( s.Start ) ) parts[ ^1 ] = parts[ ^1 ] with { End = Minutes( s.End ) };
			else parts.Add( new Part( s.Court.Number, Minutes( s.Start ), Minutes( s.End ) ) );
		}
		return parts;
	}

	private static List<int> Columns( IReadOnlyList<int> order, IEnumerable<int> courts )
	{
		var at = courts.Select( c => order.ToList().IndexOf( c ) ).Where( i => i >= 0 ).ToList();
		return at.Count == 0 ? [ .. courts.Order() ] : [ .. order.Skip( at.Min() ).Take( at.Max() - at.Min() + 1 ) ];
	}

	private static List<int> Slots( int start, int end ) => [ .. Enumerable.Range( 0, ( end - start ) / CourtDay.SlotMinutes ).Select( i => start + i * CourtDay.SlotMinutes ) ];

	/// <returns>"Court 5 8pm-9pm; Court 3 7pm-7:30pm".</returns>
	internal static string Describe( IEnumerable<Cell> cells ) => string.Join( "; ", cells
		.GroupBy( c => c.Court ).OrderBy( g => g.Key )
		.SelectMany( g =>
		{
			var list = g.Select( c => c.Start ).Order().ToList();
			var runs = new List<(int From, int To)>();
			foreach ( var s in list )
			{
				if ( runs.Count > 0 && runs[ ^1 ].To == s ) runs[ ^1 ] = ( runs[ ^1 ].From, s + CourtDay.SlotMinutes );
				else runs.Add( ( s, s + CourtDay.SlotMinutes ) );
			}
			return runs.Select( r => $"Court {g.Key} {OpenTimes.Range( r.From, r.To )}" );
		} ) );

	private static int Minutes( TimeOnly time ) => time.Hour * 60 + time.Minute;
}
