using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Courts;

/// <summary>Drag and drop on the staff Full Schedule: a booking that's one solid block moves to another start or side-by-side courts, saved through <see cref="BookingSave.SaveAsync"/> with everything else as booked (RTC-04).</summary>
public static class BookingMove
{
	/// <param name="Start">The new start, minutes after midnight; the length stays the booking's.</param>
	/// <param name="Courts">The new courts, side by side, as many as the booking has.</param>
	/// <param name="Scope">A series date: "one" or "following".</param>
	/// <param name="Conflicts">"leave" or "cancel", as Save's confirm.</param>
	public sealed record Input( int BookingId, int Start, IReadOnlyList<int> Courts, string? Scope, string? Conflicts, bool Confirmed );

	/// <param name="Message">"Moved to Courts 3-4, 5pm-6:30pm."</param>
	/// <param name="From">Where it was, for Undo.</param>
	public sealed record Moved( string Message, Place From );

	/// <param name="Start">Minutes after midnight.</param>
	public sealed record Place( int Start, IReadOnlyList<int> Courts );

	/// <summary>Exactly one is set, as <see cref="BookingSave.Result"/>.</summary>
	public sealed record Result( BookingSave.Problem? Problem, BookingSave.Check? Check, Moved? Moved );

	public static async Task<Result> MoveAsync( RtcDbContext db, IEmailSender email, Site site, Input input, string staff, DateTime now, bool anyStart )
	{
		var booking = await BookingHistory.WithParts( db ).AsNoTracking().SingleOrDefaultAsync( b => b.Id == input.BookingId && b.SiteId == site.Id && b.CancelledAt == null );
		if ( booking is null ) return Fail( "This booking was deleted meanwhile. The schedule shows what's booked now." );

		var day = await CourtDay.LoadAsync( db, site, booking.Date );
		var start = Minutes( booking.Start );
		var end = Minutes( booking.End );
		var from = booking.Segments.Select( s => s.Court.Number ).Distinct().Order().ToList();

		if ( booking.Segments.Any( s => s.Start != booking.Start || s.End != booking.End ) || !SideBySide( day.Courts, from ) )
		{
			return Fail( "A booking that changes courts, or isn't on side-by-side courts, can't be dragged. Open it to change its time or courts." );
		}

		var courts = input.Courts.Distinct().Order().ToList();
		if ( courts.Count != from.Count || !SideBySide( day.Courts, courts ) ) return Fail( $"Drop it on {from.Count} side-by-side courts." );

		var length = end - start;
		var stretches = new List<BookingSave.Stretch> { new( input.Start, input.Start + length, courts ) };

		// Save lets a Closed booking cancel what it covers; a drop never does.
		if ( BookingSave.ClashText( await StaffBookings.ListAsync( db, site.Id, booking.Date, booking.Id ), stretches ) is { } clash ) return Fail( $"{clash}." );

		var save = new BookingSave.Input(
			booking.Date.ToString( "yyyy-MM-dd" ),
			input.Start,
			input.Start + length,
			booking.Type.ToString(),
			[ new BookingSave.SegmentInput( input.Start, courts ) ],
			[ .. booking.Players.OrderBy( p => p.Sort ).Select( p => new BookingSave.PlayerInput(
				p.MemberId,
				null,
				p.CourtRateId ?? 0,
				p.CourtRate?.Kind == CourtRateKind.Custom ? ( p.RateCents / 100m ).ToString( System.Globalization.CultureInfo.InvariantCulture ) : null,
				p.GuestFeeWaived,
				p.PaidBy?.ToString()
			) ) ],
			booking.BallMachine,
			booking.PctGroupId,
			booking.ProgramName,
			booking.Instructor,
			booking.Reason,
			booking.Notes,
			input.Confirmed,
			booking.Id,
			null,
			BookingRepeat.ParseScope( input.Scope ) == BookingRepeat.Scope.Following ? "following" : "one",
			input.Conflicts,
			booking.SiteProgramId,
			booking.ProgramScheduleKey,
			booking.ProgramLevelKey,
			booking.EventId,
			booking.CourtDisplay,
			SpecialKey: booking.ProgramSpecialKey
		);

		var result = await BookingSave.SaveAsync( db, email, site, save, staff, now, anyStart );
		if ( result.Saved is not { } saved ) return new Result( result.Problem, result.Check, null );

		var where = courts.Count == 1 ? $"Court {courts[ 0 ]}" : $"Courts {courts[ 0 ]}-{courts[ ^1 ]}";
		var more = saved.Following switch { 0 => "", 1 => ", and the later date in the series", _ => $", and the {saved.Following} later dates in the series" };

		return new Result( null, null, new Moved( $"Moved to {where}, {OpenTimes.Range( input.Start, input.Start + length )}{more}.", new Place( start, from ) ) );
	}

	/// <returns>True when <paramref name="numbers"/> sit next to each other in the site's court order.</returns>
	private static bool SideBySide( IReadOnlyList<int> order, IReadOnlyList<int> numbers )
	{
		var list = order.ToList();
		var columns = numbers.Select( n => list.IndexOf( n ) ).Order().ToList();

		return columns.Count > 0 && columns[ 0 ] >= 0 && columns[ ^1 ] - columns[ 0 ] == columns.Count - 1;
	}

	private static Result Fail( string message ) => new( new BookingSave.Problem( message, null ), null, null );

	private static int Minutes( TimeOnly time ) => time.Hour * 60 + time.Minute;
}
