using System.Globalization;
using Microsoft.EntityFrameworkCore;
using static Rtc.Web.Pages.Admin.Employees.StaffLog;

namespace Rtc.Web.Pages.Admin.Employees;

/// <summary>Logging desk shifts: from the Staff Menu's Start and End, and from the Employees grid.</summary>
public static class DeskLog
{
	public const string Processed = "Accounting has processed this shift, so it can't change.";
	private const int FullShift = 8 * 60;
	private const int Ahead = 60;
	private const int LastEnd = 1425;

	/// <summary>What the Start or End Desk Shift dialog shows; every time reads as <see cref="TypedTime"/> takes it.</summary>
	/// <param name="Started">The open shift's Time In; null when there is none, so the dialog starts one.</param>
	/// <param name="Day">An open shift's day when it isn't today.</param>
	/// <param name="Now">The rounded time offered; null for a shift from an earlier day.</param>
	/// <param name="TooSoon">Rounding down puts the end at or before the start.</param>
	public sealed record Dialog( string? Started, string? Day, string? Now, bool TooSoon );

	public sealed record ShiftInput( string? At );

	/// <param name="Title">"Shift Ended", with <paramref name="Text"/> the sentence under it.</param>
	/// <param name="Open">Whether a shift is open now.</param>
	public sealed record Saved( string Title, string Text, bool Open );

	public sealed record RowInput( string? Date, string? In, string? Out );

	public static Task<DeskShift?> OpenAsync( RtcDbContext db, string email ) =>
		db.DeskShifts.SingleOrDefaultAsync( d => d.StaffEmail == email && d.TimeOut == null );

	/// <summary>To the nearest 15 minutes, and never past 11:45pm.</summary>
	public static TimeOnly RoundStart( DateTime now ) => Clock( Math.Min( ( Minutes( now ) + 7 ) / 15 * 15, 1425 ) );

	/// <summary>The latest a shift today can end: 8 hours after its start or one hour from now, whichever is later, down to the last 15 minutes and never past 11:45pm.</summary>
	public static TimeOnly LatestEnd( TimeOnly start, DateTime now ) =>
		Clock( Math.Min( Math.Max( start.Hour * 60 + start.Minute + FullShift, Minutes( now ) + Ahead ) / 15 * 15, LastEnd ) );

	/// <summary>Down to the last 15 minutes.</summary>
	public static TimeOnly RoundEnd( DateTime now ) => Clock( Minutes( now ) / 15 * 15 );

	public static async Task<Dialog> DialogAsync( RtcDbContext db, Person person, DateTime now )
	{
		if ( await OpenAsync( db, person.Email ) is not { } shift ) return new( null, null, SiteHours.Clock( RoundStart( now ) ), false );

		var today = shift.Date == DateOnly.FromDateTime( now );
		var end = RoundEnd( now );
		return new( SiteHours.Clock( shift.TimeIn ), today ? null : Day( shift.Date ), today ? SiteHours.Clock( end ) : null, today && end <= shift.TimeIn );
	}

	public static async Task<(Saved? Saved, IReadOnlyList<LogProblem> Problems)> StartAsync( RtcDbContext db, Person person, ShiftInput input, DateTime now )
	{
		if ( await OpenAsync( db, person.Email ) is { } open ) return ( null, [ AlreadyOpen( open ) ] );

		var (time, problem) = TypedTime.Read( input.At );
		if ( time is not { } at ) return ( null, [ new( "at", problem! ) ] );

		var problems = new List<LogProblem>();
		var today = DateOnly.FromDateTime( now );
		if ( at > RoundStart( now ) ) problems.Add( new( "at", "A shift can't start later than now." ) );
		if ( await OverlapAsync( db, person.Email, null, today, at, null ) is { } clash ) problems.Add( new( "at", clash ) );
		if ( problems.Count > 0 ) return ( null, problems );

		db.DeskShifts.Add( new DeskShift { StaffEmail = person.Email, StaffName = person.Name, Date = today, TimeIn = at, CreatedAt = now } );
		try
		{
			await db.SaveChangesAsync();
		}
		catch ( DbUpdateException )
		{
			// A second click or tab started one first; the one-open-shift index refused this one.
			db.ChangeTracker.Clear();
			if ( await OpenAsync( db, person.Email ) is not { } first ) throw;
			return ( null, [ AlreadyOpen( first ) ] );
		}

		return ( new( "Shift Started", $"You started at {SiteHours.Clock( at )}. End it from the staff menu when you leave.", true ), [] );
	}

	public static async Task<(Saved? Saved, IReadOnlyList<LogProblem> Problems)> EndAsync( RtcDbContext db, Person person, ShiftInput input, DateTime now )
	{
		if ( await OpenAsync( db, person.Email ) is not { } shift ) return ( null, [ new( null, "You don't have a shift to end. It may have been ended in another window." ) ] );

		var (time, problem) = TypedTime.Read( input.At );
		if ( time is not { } at ) return ( null, [ new( "at", problem! ) ] );

		var problems = new List<LogProblem>();
		await CheckEndAsync( db, person.Email, shift.Id, shift.Date, shift.TimeIn, at, now, "at", $"The end must be after {SiteHours.Clock( shift.TimeIn )}.", problems );
		if ( problems.Count > 0 ) return ( null, problems );

		shift.TimeOut = at;
		Touch( shift, person, now );
		await db.SaveChangesAsync();

		var day = shift.Date == DateOnly.FromDateTime( now ) ? "" : $"{Day( shift.Date )}, ";
		return ( new( "Shift Ended", $"{day}{SiteHours.Clock( shift.TimeIn )} to {SiteHours.Clock( at )}, {Hours( shift )} hours.", false ), [] );
	}

	/// <param name="shift">Null adds one for the person.</param>
	/// <param name="accounting">Accounting is saving, on anyone's shift, processed or not.</param>
	/// <returns>Every problem, or none once saved. Time Out can stay blank only on a shift that is already open.</returns>
	public static async Task<IReadOnlyList<LogProblem>> SaveRowAsync( RtcDbContext db, Person person, DeskShift? shift, RowInput input, DateTime now, bool accounting = false )
	{
		if ( !accounting && shift?.ProcessedAt is not null ) return [ new( null, Processed ) ];

		var owner = shift?.StaffEmail ?? person.Email;
		var problems = new List<LogProblem>();
		var today = DateOnly.FromDateTime( now );
		var hasDate = DateOnly.TryParseExact( input.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date ) && date <= today;
		if ( !hasDate ) problems.Add( new( "date", "Choose a date that isn't in the future." ) );

		var staysOpen = shift is { TimeOut: null } && string.IsNullOrWhiteSpace( input.Out );
		var (timeIn, inProblem) = TypedTime.Read( input.In );
		var (timeOut, outProblem) = staysOpen ? ( null, null ) : TypedTime.Read( input.Out );
		if ( inProblem is not null ) problems.Add( new( "in", $"Time In: {inProblem}" ) );
		if ( outProblem is not null ) problems.Add( new( "out", $"Time Out: {outProblem}" ) );

		if ( hasDate && date == today && timeIn > RoundStart( now ) ) problems.Add( new( "in", "A shift can't start later than now." ) );
		if ( timeIn is { } from && timeOut is { } to )
		{
			if ( hasDate ) await CheckEndAsync( db, owner, shift?.Id, date, from, to, now, "out", "Time Out must be after Time In.", problems );
			else if ( to <= from ) problems.Add( new( "out", "Time Out must be after Time In." ) );
		}
		else if ( staysOpen && hasDate && timeIn is { } start && await OverlapAsync( db, owner, shift!.Id, date, start, null ) is { } clash ) problems.Add( new( "in", clash ) );

		if ( problems.Count > 0 ) return problems;

		if ( shift is null )
		{
			shift = new DeskShift { StaffEmail = person.Email, StaffName = person.Name, CreatedAt = now };
			db.DeskShifts.Add( shift );
		}
		else Touch( shift, person, now );

		shift.Date = date;
		shift.TimeIn = timeIn!.Value;
		shift.TimeOut = timeOut;

		return await TrySaveAsync( db ) ? [] : [ new( null, accounting ? Changed : Processed ) ];
	}

	/// <returns>"4.50"; blank for an open shift.</returns>
	public static string Hours( DeskShift shift ) => Length( shift ) is { } minutes ? TeachingLog.Hours( minutes ) : "";

	/// <returns>What follows the date on a card: ", 8:00am-12:15pm (4.25h)", or ", 8:00am" while open.</returns>
	public static string Card( DeskShift shift ) => shift.TimeOut is { } to
		? $", {SiteHours.Clock( shift.TimeIn )}-{SiteHours.Clock( to )} ({( to - shift.TimeIn ).TotalHours.ToString( "0.##", CultureInfo.InvariantCulture )}h)"
		: $", {SiteHours.Clock( shift.TimeIn )}";

	/// <returns>Minutes; null for an open shift.</returns>
	public static int? Length( DeskShift shift ) => shift.TimeOut is { } to ? (int)( to - shift.TimeIn ).TotalMinutes : null;

	private static async Task CheckEndAsync( RtcDbContext db, string email, int? id, DateOnly date, TimeOnly from, TimeOnly to, DateTime now, string field, string order, List<LogProblem> problems )
	{
		if ( to <= from ) problems.Add( new( field, order ) );
		if ( date == DateOnly.FromDateTime( now ) && to > LatestEnd( from, now ) ) problems.Add( new( field, TooLate( from, now ) ) );
		if ( to > from && await OverlapAsync( db, email, id, date, from, to ) is { } clash ) problems.Add( new( field, clash ) );
	}

	/// <returns>The latest end, and while that is 8 hours after the start, when a later one opens up.</returns>
	private static string TooLate( TimeOnly start, DateTime now )
	{
		var latest = LatestEnd( start, now );
		var message = $"The end can't be later than {SiteHours.Clock( latest )}";
		if ( latest != start.AddMinutes( FullShift ) || latest == Clock( LastEnd ) ) return $"{message}.";

		return $"{message}, 8 hours after the start. From {SiteHours.Clock( latest.AddMinutes( 15 - Ahead ) )} on, you can end the shift up to one hour later than the current time.";
	}

	/// <param name="to">Null for an open shift, which runs to the end of the day.</param>
	private static async Task<string?> OverlapAsync( RtcDbContext db, string email, int? id, DateOnly date, TimeOnly from, TimeOnly? to )
	{
		var others = await db.DeskShifts.AsNoTracking().Where( d => d.StaffEmail == email && d.Date == date && d.Id != id ).OrderBy( d => d.TimeIn ).ToListAsync();
		var clash = others.FirstOrDefault( d => from < ( d.TimeOut ?? TimeOnly.MaxValue ) && ( to ?? TimeOnly.MaxValue ) > d.TimeIn );

		return clash is null ? null
			: clash.TimeOut is { } end ? $"That overlaps {SiteHours.Clock( clash.TimeIn )}-{SiteHours.Clock( end )}, already logged that day."
			: $"That overlaps the shift started at {SiteHours.Clock( clash.TimeIn )}, which is still open.";
	}

	private static LogProblem AlreadyOpen( DeskShift shift ) => new( null, $"You already started a shift at {SiteHours.Clock( shift.TimeIn )} on {Day( shift.Date )}. Reload the page to end it." );

	private static string Day( DateOnly date ) => date.ToString( "dddd, MMMM d", CultureInfo.InvariantCulture );
	private static int Minutes( DateTime now ) => now.Hour * 60 + now.Minute;
	private static TimeOnly Clock( int minutes ) => new( minutes / 60, minutes % 60 );
}