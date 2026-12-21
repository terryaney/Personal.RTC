using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Courts;

namespace Rtc.Web.Pages.Admin.Programs;

internal static class AutoSchedule
{
	internal const string NoUpcomingClasses = "There are no upcoming classes on those dates.";
	internal const string UnalignedClasses = "The class times don't form a continuous block that starts and ends on the hour or half-hour.";

	internal sealed record Result( int Booked, IReadOnlyList<Conflict> Conflicts, string? Error = null, bool RequiresConfirmation = false );
	internal sealed record Conflict( DateOnly Date, string Time, string Reason );
	internal sealed record WeeklyTime( DayOfWeek Day, TimeOnly Start, TimeOnly End );
	/// <summary>What's scheduled on its own in a schedule: a level's weekly rows, or one special day's times for that level.</summary>
	internal sealed record Choice( ProgramLevel Level, HoursRow? Special = null )
	{
		internal string? SpecialKey => Special?.Key;
		internal bool Is( WeeklyClass c ) => c.Level.Key == Level.Key && c.Special?.Key == SpecialKey;
		internal bool Is( WeeklyBlock b ) => Is( b.Classes[ 0 ] );
	}
	internal sealed record WeeklyClass( ProgramLevel Level, WeeklyTime Time, HoursRow? Special = null );
	internal sealed record WeeklyBlock( WeeklyTime Time, IReadOnlyList<WeeklyClass> Classes )
	{
		internal string? CourtDisplay
		{
			get
			{
				var later = Classes.Skip( 1 ).Select( c => $"{ProgramNames.Compact( c.Level.Name, c.Level.MediumName, c.Level.ShortName )} {Range( c.Time )}" );
				var parts = Classes[ 0 ].Special?.Label is { } label ? later.Prepend( label ) : later;
				return parts.Any() ? string.Join( ", ", parts ) : null;
			}
		}
	}
	internal sealed record ScheduleWeek( ProgramSchedule Schedule, IReadOnlyList<WeeklyBlock> Blocks, IReadOnlyList<WeeklyClass> Ungrouped );
	internal sealed record Occurrence( WeeklyTime Time, DateOnly Date );
	internal sealed record ClassBooking( int ProgramId, string? ScheduleKey, string? LevelKey, string? SpecialKey, DateOnly Date, TimeOnly Start, TimeOnly End,
		int? SeriesId, int[] Courts );
	internal sealed record Plan( IReadOnlyList<Occurrence> Dates, string? Error );

	internal static IQueryable<Booking> ClassBookings( RtcDbContext db, int siteId ) =>
		db.Bookings.AsNoTracking().Where( b => b.SiteId == siteId && b.SiteProgramId != null && b.Type == BookingType.Program );

	internal static async Task<List<ClassBooking>> LoadBookingsAsync( IQueryable<Booking> bookings, int? programId = null )
	{
		if ( programId is { } id ) bookings = bookings.Where( b => b.SiteProgramId == id );
		var rows = await bookings.Select( b => new
		{
			ProgramId = b.SiteProgramId!.Value, b.ProgramScheduleKey, b.ProgramLevelKey, b.ProgramSpecialKey, b.Date, b.Start, b.End, b.SeriesId,
			Courts = b.Segments.OrderBy( s => s.Court.Number ).Select( s => s.Court.Number ).ToArray()
		} ).ToListAsync();
		return [ .. rows.Select( b => new ClassBooking( b.ProgramId, b.ProgramScheduleKey, b.ProgramLevelKey, b.ProgramSpecialKey, b.Date, b.Start, b.End, b.SeriesId, b.Courts ) ) ];
	}

	internal static async Task<DateRange> DefaultRangeAsync( RtcDbContext db, int siteId, DateOnly today )
	{
		var season = await db.SiteSeasons.AsNoTracking().Where( s => s.SiteId == siteId && s.LastDate >= today )
			.OrderBy( s => s.FirstDate ).FirstOrDefaultAsync();
		var first = season is not null && season.FirstDate > today ? season.FirstDate : today;
		return new DateRange { First = first, Last = season?.LastDate ?? first };
	}

	/// <returns>The schedule's sessions, or one session from <paramref name="first"/> through <paramref name="last"/> when it has none.</returns>
	internal static IReadOnlyList<ProgramSession> Sessions( ProgramSchedule schedule, DateOnly first, DateOnly last ) =>
		schedule.Sessions.Count > 0 ? schedule.Sessions : [ new ProgramSession { Name = schedule.Name, Ranges = [ new DateRange { First = first, Last = last } ] } ];

	/// <returns>The first date in <paramref name="range"/> the choice still has a class, or the range's first date when it has none.</returns>
	internal static DateOnly FirstClassDate( ScheduleWeek week, Choice choice, DateRange range, DateTime now ) =>
		BuildPlan( week, choice, Sessions( week.Schedule, range.First, range.Last ), now ).Dates is [ var first, .. ] ? first.Date : range.First;

	/// <returns>The sessions staff can pick, by their index in the schedule: those with a date today or later.</returns>
	internal static IEnumerable<(int Index, ProgramSession Session)> UpcomingSessions( ProgramSchedule schedule, DateOnly today ) =>
		schedule.Sessions.Select( ( session, index ) => ( index, session ) ).Where( s => s.session.Ranges.Any( r => r.Last >= today ) );

	internal static Plan BuildPlan( ScheduleWeek week, Choice choice, IEnumerable<ProgramSession> sessions, DateTime now )
	{
		var ungrouped = week.Ungrouped.Where( choice.Is ).ToList();
		if ( ungrouped.Any( c => c.Time.End <= c.Time.Start ) ) return new( [], "A class ends at or before it starts." );
		if ( ungrouped.Count > 0 ) return new( [], UnalignedClasses );
		var times = week.Blocks.Where( choice.Is ).Select( b => b.Time ).ToList();
		if ( times.Count == 0 ) return new( [], "Add weekly hours for this level first." );

		var dates = times.SelectMany( slot => Dates( sessions, slot.Day, FirstDay( slot, now ) ).Select( date => new Occurrence( slot, date ) ) )
			.OrderBy( o => o.Date ).ThenBy( o => o.Time.Start ).ToList();
		return dates.Count == 0 ? new( [], NoUpcomingClasses ) : new( dates, null );
	}

	/// <returns>This choice's bookings from today or the session's first date, whichever is later, with no end date; Schedule Session refuses to run while there are any.</returns>
	internal static List<ClassBooking> Booked( SiteProgram program, ProgramSchedule schedule, Choice choice, ProgramSession session, DateOnly today,
		IEnumerable<ClassBooking> bookings )
	{
		var from = session.Ranges.Count == 0 ? today : new[] { today, session.Ranges.Min( r => r.First ) }.Max();
		return [ .. bookings.Where( b => b.Date >= from
			&& ( b.ScheduleKey == schedule.Key || b.ScheduleKey is null && program.Schedules.Count == 1 )
			&& ( b.LevelKey == choice.Level.Key || b.LevelKey is null && program.Levels.Count == 1 )
			&& b.SpecialKey == choice.SpecialKey ).OrderBy( b => b.Date ).ThenBy( b => b.Start ) ];
	}

	internal const string FutureBookingsRule = "Schedule Session can only schedule from today forward when this class has no future bookings.";
	internal const string FutureBookingsWaysOn = "Book the class by hand on the Courts page, managing its dates and skips yourself, or delete the future bookings and use Schedule Session again.";

	internal static string AlreadyBooked( IReadOnlyList<ClassBooking> booked ) =>
		$"{FutureBookingsRule} It has {( booked.Count == 1 ? "1 future booking" : $"{booked.Count} future bookings" )}, starting {booked[ 0 ].Date:ddd, MMM d, yyyy}. {FutureBookingsWaysOn}";

	internal static string Describe( ClassBooking booking ) =>
		$"{booking.Date:ddd, MMM d, yyyy}, {OpenTimes.Range( Minutes( booking.Start ), Minutes( booking.End ) )}"
		+ ( booking.Courts.Length switch { 0 => "", 1 => $", Court {booking.Courts[ 0 ]}", _ => $", Courts {string.Join( ", ", booking.Courts.Order() )}" } );

	internal static bool HasUnbookedUnalignedStart( IReadOnlyList<ScheduleWeek> weeks, bool singleLevel, DateOnly first, DateOnly last, DateTime now,
		IEnumerable<ClassBooking> bookings )
	{
		var starts = ( from week in weeks
			from lesson in week.Ungrouped
			let time = lesson.Time
			where time.End > time.Start && QuarterHour( time.Start ) && QuarterHour( time.End )
			let dates = Dates( Sessions( week.Schedule, first, last ), time.Day, FirstDay( time, now ) )
			where dates.Count > 0
			orderby dates[ 0 ], time.Start
			select ( week.Schedule, Lesson: lesson, Date: dates[ 0 ] ) ).ToList();
		if ( starts.Count == 0 ) return false;

		var earliest = starts[ 0 ];
		var onDate = bookings.Where( b => b.Date == earliest.Date ).ToList();
		return starts.TakeWhile( s => s.Date == earliest.Date && s.Lesson.Time.Start == earliest.Lesson.Time.Start ).Any( s =>
			!onDate.Any( b => ( b.ScheduleKey == s.Schedule.Key || b.ScheduleKey is null && weeks.Count == 1 )
				&& ( b.LevelKey == s.Lesson.Level.Key || b.LevelKey is null && singleLevel )
				&& b.SpecialKey == s.Lesson.Special?.Key
				&& b.Start <= s.Lesson.Time.Start && b.End >= s.Lesson.Time.End ) );
	}

	internal static async Task<string?> RangeErrorAsync( RtcDbContext db, SiteProgram program, ProgramSchedule schedule, DateOnly today, DateOnly? first, DateOnly? last )
	{
		if ( schedule.Sessions.Count > 0 ) return null;
		if ( first is null || last is null || first < today || last < first ) return "Choose a date range starting today or later.";
		return last > await BookingRepeat.MaxUntilAsync( db, program.SiteId, first.Value ) ? "End the date range within the site's season." : null;
	}

	/// <returns>The session staff picked, or From and Through as one session for a schedule without sessions; null when the pick is gone or past.</returns>
	internal static ProgramSession? Session( ProgramSchedule schedule, int? index, DateOnly? first, DateOnly? last, DateOnly today ) =>
		schedule.Sessions.Count == 0 ? Sessions( schedule, first!.Value, last!.Value )[ 0 ]
		: UpcomingSessions( schedule, today ).Where( s => s.Index == index ).Select( s => s.Session ).FirstOrDefault();

	/// <returns>The weekdays the plan books, Monday first.</returns>
	internal static IReadOnlyList<DayOfWeek> Days( Plan plan ) => [ .. plan.Dates.Select( o => o.Time.Day ).Distinct().OrderBy( Weekday ) ];

	internal static int Weekday( DayOfWeek day ) => ( (int)day + 6 ) % 7;

	/// <returns>For each weekday of the plan, why each court can't take its first class date: "booked", "closed" for a Closed booking, or the site's reason when it isn't open then.</returns>
	internal static async Task<Dictionary<DayOfWeek, Dictionary<int, string>>> CourtProblemsAsync( RtcDbContext db, Site site, Plan plan, IReadOnlyList<int> courts )
	{
		var problems = Days( plan ).ToDictionary( d => d, _ => new Dictionary<int, string>() );
		var firsts = problems.Keys.ToDictionary( d => d, d => plan.Dates.Where( o => o.Time.Day == d ).Select( o => o.Date ).Min() );
		if ( firsts.Count == 0 ) return problems;

		var dates = firsts.Values.Distinct().ToList();
		var hours = await SiteHours.LoadAsync( db, dates.Min(), dates.Max() );
		var held = await db.BookingSegments.AsNoTracking()
			.Where( s => s.Booking.SiteId == site.Id && dates.Contains( s.Booking.Date ) && !s.Booking.MovedInside && courts.Contains( s.Court.Number ) )
			.Select( s => new { s.Booking.Date, Court = s.Court.Number, s.Start, s.End, s.Booking.Type } )
			.ToListAsync();
		foreach ( var (day, byCourt) in problems )
		{
			var times = plan.Dates.Where( o => o.Date == firsts[ day ] ).Select( o => o.Time ).ToList();
			var notOpen = times.Select( t => BookingRepeat.NotOpen( hours.For( site.Id, firsts[ day ] ), Minutes( t.Start ), Minutes( t.End ) ) ).FirstOrDefault( why => why is not null );
			foreach ( var court in courts )
			{
				var hit = held.Where( h => h.Court == court && h.Date == firsts[ day ] && times.Any( t => h.Start < t.End && h.End > t.Start ) )
					.Select( h => h.Type == BookingType.Closed ? "closed" : "booked" ).OrderDescending().FirstOrDefault();
				if ( ( notOpen ?? hit ) is { } why ) byCourt[ court ] = why;
			}
		}
		return problems;
	}

	/// <param name="courtsByDay">The courts picked for each weekday; every weekday the plan books needs at least one.</param>
	/// <param name="account">The staff member for the audit rows, as <see cref="BookingAudits.Account"/> words it.</param>
	internal static async Task<Result> RunAsync( RtcDbContext db, SiteProgram program, ProgramSchedule schedule, Choice choice, int? sessionIndex,
		IReadOnlyDictionary<DayOfWeek, int[]>? courtsByDay, DateOnly? first, DateOnly? last, bool confirmed, string staff, string account, DateTime now )
	{
		var level = choice.Level;
		var today = DateOnly.FromDateTime( now );
		await using var transaction = await db.Database.BeginTransactionAsync();
		var courts = await db.Courts.Where( c => c.SiteId == program.SiteId && c.Active ).ToDictionaryAsync( c => c.Number );
		try
		{
			if ( await RangeErrorAsync( db, program, schedule, today, first, last ) is { } rangeError ) return Error( rangeError );
			if ( Session( schedule, sessionIndex, first, last, today ) is not { } session ) return Error( "Choose a session." );
			var weeks = Weeks( program );
			var week = weeks.Single( w => w.Schedule.Key == schedule.Key );
			var bookings = await LoadBookingsAsync( ClassBookings( db, program.SiteId ).Where( b => b.Date >= today ), program.Id );
			if ( Booked( program, schedule, choice, session, today, bookings ) is { Count: > 0 } booked ) return Error( AlreadyBooked( booked ) );
			var plan = BuildPlan( week, choice, [ session ], now );
			if ( plan.Error is { } planError ) return Error( planError );
			var picked = new Dictionary<DayOfWeek, int[]>();
			foreach ( var day in Days( plan ) )
			{
				if ( courtsByDay?.GetValueOrDefault( day ) is not { Length: > 0 } dayCourts || dayCourts.Any( c => !courts.ContainsKey( c ) ) )
					return Error( $"Choose one or more active courts at this site for {day}." );
				picked[ day ] = [ .. dayCourts.Distinct().Order() ];
			}
			var problems = await CourtProblemsAsync( db, program.Site, plan, [ .. courts.Keys ] );
			foreach ( var (day, numbers) in picked )
			{
				if ( numbers.FirstOrDefault( problems[ day ].ContainsKey ) is var bad and > 0 )
				{
					return Error( $"Court {bad} can't take the first {day} class, {plan.Dates.First( o => o.Time.Day == day ).Date:ddd, MMM d}: {problems[ day ][ bad ]}. Choose other courts for {day}." );
				}
			}

			var holds = new Dictionary<(DateOnly Date, int Court, int Slot), BookingSeries>();
			var runs = new List<(BookingSeries Series, List<DateOnly> Free)>();
			var conflicts = new List<Conflict>();
			var blocks = week.Blocks.Where( choice.Is ).ToDictionary( b => b.Time );
			var namedLevel = program.Levels.Count > 1 ? level : null;
			foreach ( var group in plan.Dates.OrderBy( o => o.Time.Day ).ThenBy( o => o.Time.Start ).ThenBy( o => o.Time.End ).GroupBy( o => o.Time ) )
			{
				var slot = group.Key;
				var dates = group.Select( o => o.Date ).ToList();
				var run = new BookingSeries
				{
					SiteId = program.SiteId, FirstDate = dates[ 0 ], LastDate = dates[ ^1 ], Weekdays = BookingDialog.DayFlag( dates[ 0 ] ),
					Start = slot.Start, End = slot.End, Type = BookingType.Program, SiteProgramId = program.Id, ProgramScheduleKey = schedule.Key,
					ProgramLevelKey = namedLevel?.Key, ProgramName = program.Name, ProgramSchedule = schedule.Name, ProgramLevel = namedLevel?.Name,
					ProgramSpecialKey = choice.SpecialKey, ProgramSpecial = choice.Special?.Label,
					CourtDisplay = blocks[ slot ].CourtDisplay, CreatedBy = staff, CreatedAt = now
				};
				var (free, blocked) = await CheckDatesAsync( db, program.Site, run, picked[ slot.Day ], dates, holds );
				runs.Add( ( run, free ) );
				conflicts.AddRange( blocked.Select( s => new Conflict( s.Date, OpenTimes.Range( Minutes( run.Start ), Minutes( run.End ) ), s.Why ) ) );
			}
			var orderedConflicts = conflicts.OrderBy( c => c.Date ).ThenBy( c => c.Time ).ToList();
			if ( orderedConflicts.Count > 0 && !confirmed ) return new Result( 0, orderedConflicts, RequiresConfirmation: true );

			var added = new List<Booking>();
			foreach ( var (run, free) in runs.Where( r => r.Free.Count > 0 ) )
			{
				run.FirstDate = free[ 0 ];
				run.LastDate = free[ ^1 ];
				db.BookingSeries.Add( run );
				var dates = free.Select( d => MakeBooking( run, d, picked[ d.DayOfWeek ], courts, staff, now ) ).ToList();
				added.AddRange( dates );
				db.BookingAudits.Add( BookingAudits.Created( dates, account, now ) );
			}
			db.Bookings.AddRange( added );
			await db.SaveChangesAsync();
			await transaction.CommitAsync();
			return new Result( added.Count, orderedConflicts );
		}
		catch ( DbUpdateException )
		{
			return Error( "Court availability changed while scheduling. Run the action again." );
		}
	}

	private static async Task<(List<DateOnly> Free, List<BookingRepeat.Skip> Blocked)> CheckDatesAsync( RtcDbContext db, Site site, BookingSeries run,
		IReadOnlyList<int> numbers, IReadOnlyList<DateOnly> dates, Dictionary<(DateOnly Date, int Court, int Slot), BookingSeries> holds )
	{
		const int slotMinutes = BookingSegment.SlotMinutes;
		var start = Minutes( run.Start );
		var end = Minutes( run.End );
		var unavailable = ( await BookingRepeat.SkipsAsync( db, site, dates, start, end, [ new BookingSave.Stretch( start, end, [ .. numbers ] ) ], [] ) ).ToDictionary( s => s.Date );
		var slots = ( from court in numbers
			from slot in Enumerable.Range( start / slotMinutes, ( end - start ) / slotMinutes )
			select ( Court: court, Slot: slot ) ).ToArray();
		var free = new List<DateOnly>();
		var blocked = new List<BookingRepeat.Skip>();
		foreach ( var date in dates )
		{
			if ( unavailable.TryGetValue( date, out var skip ) )
			{
				blocked.Add( skip );
				continue;
			}
			var (court, holder) = slots.Select( s => ( s.Court, holds.GetValueOrDefault( ( date, s.Court, s.Slot ) ) ) ).FirstOrDefault( h => h.Item2 is not null );
			if ( holder is not null )
			{
				var name = BookingSave.ProgramTitle( holder.ProgramName, holder.ProgramLevel );
				var time = OpenTimes.Range( Minutes( holder.Start ), Minutes( holder.End ) );
				blocked.Add( new BookingRepeat.Skip( date, $"Court {court} would be booked by {name} at {time} in this run." ) );
				continue;
			}
			foreach ( var (number, slot) in slots ) holds[( date, number, slot )] = run;
			free.Add( date );
		}
		return (free, blocked);
	}

	private static Booking MakeBooking( BookingSeries run, DateOnly date, IEnumerable<int> numbers, IReadOnlyDictionary<int, Court> courts, string staff, DateTime now )
	{
		var booking = new Booking
		{
			Series = run, SiteId = run.SiteId, Date = date, Start = run.Start, End = run.End, Type = BookingType.Program,
			SiteProgramId = run.SiteProgramId, ProgramScheduleKey = run.ProgramScheduleKey, ProgramLevelKey = run.ProgramLevelKey,
			ProgramName = run.ProgramName, ProgramSchedule = run.ProgramSchedule, ProgramLevel = run.ProgramLevel,
			ProgramSpecialKey = run.ProgramSpecialKey, ProgramSpecial = run.ProgramSpecial, CourtDisplay = run.CourtDisplay, Notes = run.Notes, CreatedBy = staff, CreatedAt = now
		};
		foreach ( var number in numbers )
		{
			var segment = new BookingSegment { Booking = booking, Court = courts[ number ], Start = run.Start, End = run.End };
			segment.FillSlots( date );
			booking.Segments.Add( segment );
		}
		return booking;
	}

	internal static IReadOnlyList<ScheduleWeek> Weeks( SiteProgram program ) => [ .. program.Schedules.Select( schedule => Week( program, schedule ) ) ];

	internal static IEnumerable<HoursRow> SpecialDays( ProgramSchedule schedule ) => schedule.Hours.Where( r => r is { Label: not null, Key: not null } );

	/// <returns>Every level's regular choice, then each special day's, level by level; some have no class times.</returns>
	internal static IEnumerable<Choice> Choices( SiteProgram program, ProgramSchedule schedule ) =>
		from special in SpecialDays( schedule ).Prepend( null! )
		from level in program.Levels
		select new Choice( level, special );

	private static ScheduleWeek Week( SiteProgram program, ProgramSchedule schedule )
	{
		var blocks = new List<WeeklyBlock>();
		var ungrouped = new List<WeeklyClass>();
		foreach ( var day in Choices( program, schedule ).GroupBy( c => c.SpecialKey ) )
		{
			var classes = ( from choice in day
				from time in WeeklyTimes( schedule, choice.Level.Key, choice.SpecialKey )
				select new WeeklyClass( choice.Level, time, choice.Special ) ).ToList();
			Chain( classes, blocks, ungrouped );
		}
		return new ScheduleWeek( schedule, blocks, ungrouped );
	}

	private static void Chain( List<WeeklyClass> classes, List<WeeklyBlock> blocks, List<WeeklyClass> ungrouped )
	{
		var valid = classes.Where( c => c.Time.End > c.Time.Start ).ToList();
		var starts = valid.ToLookup( c => ( c.Time.Day, c.Time.Start ) );
		var ends = valid.ToLookup( c => ( c.Time.Day, c.Time.End ) );
		var grouped = new HashSet<WeeklyClass>();
		foreach ( var first in valid.Where( c => OnSlot( c.Time.Start ) ) )
		{
			if ( !OnSlot( first.Time.End ) && starts[( first.Time.Day, first.Time.Start )].Count( c => c.Level.Key == first.Level.Key ) > 1 ) continue;
			var chain = new List<WeeklyClass> { first };
			var end = first.Time.End;
			while ( !OnSlot( end ) && QuarterHour( end ) )
			{
				var next = starts[( first.Time.Day, end )].Take( 2 ).ToArray();
				if ( ends[( first.Time.Day, end )].Skip( 1 ).Any() || next is not [var following]
					|| chain.Any( c => c.Level.Key == following.Level.Key ) ) break;
				chain.Add( following );
				end = following.Time.End;
			}
			if ( !OnSlot( end ) ) continue;
			blocks.Add( new WeeklyBlock( first.Time with { End = end }, chain ) );
			grouped.UnionWith( chain );
		}
		ungrouped.AddRange( classes.Where( c => !grouped.Contains( c ) ) );
	}

	private static IEnumerable<WeeklyTime> WeeklyTimes( ProgramSchedule schedule, string levelKey, string? specialKey ) =>
		( from row in schedule.Hours
		  where specialKey is null ? row.Label is null : row.Key == specialKey
		  from day in row.Days
		  from cell in row.Cells
		  where cell.LevelKey == levelKey
		  from time in cell.Times
		  select new WeeklyTime( day, time.Start, time.End ) ).Distinct();

	private static DateOnly FirstDay( WeeklyTime time, DateTime now ) =>
		DateOnly.FromDateTime( Minutes( time.Start ) < BookingDialog.CurrentSlot( now ) ? now.AddDays( 1 ) : now );

	internal static List<DateOnly> Dates( IEnumerable<ProgramSession> sessions, DayOfWeek day, DateOnly today )
	{
		var dates = new SortedSet<DateOnly>();
		foreach ( var session in sessions )
		{
			foreach ( var range in session.Ranges )
			{
				var start = range.First > today ? range.First : today;
				var offset = ( (int)day - (int)start.DayOfWeek + 7 ) % 7;
				for ( var at = start.DayNumber + offset; at <= range.Last.DayNumber; at += 7 )
				{
					var date = DateOnly.FromDayNumber( at );
					if ( !session.Skips.Any( s => s.First <= date && s.Last >= date ) ) dates.Add( date );
				}
			}
		}
		return [ .. dates ];
	}

	private static bool OnSlot( TimeOnly time ) => time.Ticks % ( TimeSpan.TicksPerMinute * BookingSegment.SlotMinutes ) == 0;
	private static bool QuarterHour( TimeOnly time ) => time.Ticks % ( TimeSpan.TicksPerMinute * 15 ) == 0;
	internal static string Range( WeeklyTime time ) => OpenTimes.Range( Minutes( time.Start ), Minutes( time.End ) );
	private static int Minutes( TimeOnly time ) => time.Hour * 60 + time.Minute;
	private static Result Error( string message ) => new( 0, [], message );
}
