using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Courts;

namespace Rtc.Web.Pages.Admin.Programs;

internal static class AutoSchedule
{
	internal sealed record Result( int Booked, IReadOnlyList<Conflict> Conflicts, string? Error = null, bool RequiresConfirmation = false );
	internal sealed record Conflict( DateOnly Date, string Time, string Reason );
	private sealed record WeeklyTime( DayOfWeek Day, TimeOnly Start, TimeOnly End, ProgramLevel? Level );

	internal static async Task<HashSet<(int ProgramId, string ScheduleKey)>> RetryKeysAsync( RtcDbContext db, int siteId, DateTime now, int? programId = null )
	{
		var today = DateOnly.FromDateTime( now );
		var slot = BookingDialog.CurrentSlot( now );
		var runs = await db.BookingSeries.AsNoTracking().Where( s => s.SiteId == siteId && s.SiteProgramId != null && s.ProgramScheduleKey != null
			&& s.LastDate >= today && ( programId == null || s.SiteProgramId == programId ) )
			.Select( s => new { s.SiteProgramId, s.ProgramScheduleKey, s.Start, s.SkippedDates } ).ToListAsync();
		return runs.Where( s => s.SkippedDates.Any( d => d > today || d == today && Minutes( s.Start ) >= slot ) )
			.Select( s => ( s.SiteProgramId!.Value, s.ProgramScheduleKey! ) ).ToHashSet();
	}

	internal static async Task<Result> RunAsync( RtcDbContext db, SiteProgram program, ProgramSchedule schedule, int[]? courtNumbers,
		DateOnly? first, DateOnly? last, bool retry, bool confirmed, string staff, DateTime now )
	{
		var today = DateOnly.FromDateTime( now );
		var currentSlot = BookingDialog.CurrentSlot( now );
		await using var transaction = await db.Database.BeginTransactionAsync();
		var courts = await db.Courts.Where( c => c.SiteId == program.SiteId && c.Active ).ToDictionaryAsync( c => c.Number );
		var series = await db.BookingSeries.Where( s => s.SiteProgramId == program.Id && s.ProgramScheduleKey == schedule.Key && s.LastDate >= today )
			.OrderBy( s => s.Id ).ToListAsync();
		var candidates = new List<(BookingSeries Series, IReadOnlyList<DateOnly> Dates)>();
		try
		{
			if ( retry )
			{
				foreach ( var run in series.Where( s => s.SkippedDates.Count > 0 ) )
				{
					var existing = await db.Bookings.Where( b => b.SeriesId == run.Id ).Select( b => b.Date ).ToListAsync();
					var dates = run.SkippedDates.Where( d => d >= FirstFor( run.Start ) && d <= run.LastDate ).Except( existing ).ToList();
					candidates.Add( ( run, dates ) );
				}
			}
			else
			{
				if ( courtNumbers is not { Length: > 0 } || courtNumbers.Any( c => !courts.ContainsKey( c ) ) ) return Error( "Choose one or more active courts at this site." );
				if ( schedule.Sessions.Count == 0 )
				{
					if ( first is null || last is null || first < today || last < first ) return Error( "Choose a date range starting today or later." );
					if ( last > await BookingRepeat.MaxUntilAsync( db, program.SiteId, first.Value ) ) return Error( "End the date range within the site's season." );
				}

				var times = WeeklyTimes( program, schedule ).ToList();
				if ( times.Count == 0 ) return Error( "Add weekly hours to this schedule first." );
				if ( times.Any( t => !OnSlot( t.Start ) || !OnSlot( t.End ) || t.End <= t.Start ) ) return Error( "Use half-hour start and end times in Weekly Hours before auto-scheduling." );
				var existing = await db.Bookings.Where( b => b.SiteProgramId == program.Id && b.Date >= today )
					.Select( b => new { b.Date, b.Start, b.End, b.ProgramScheduleKey, b.ProgramLevelKey } ).ToListAsync();
				var used = existing.Where( b => b.ProgramScheduleKey == schedule.Key || b.ProgramScheduleKey is null && program.Schedules.Count == 1 )
					.ToLookup( b => ( b.Start, b.End ) );
				var numbers = courtNumbers.Distinct().Order().ToArray();
				var anyDates = false;
				foreach ( var slot in times )
				{
					var dates = Dates( schedule, slot.Day, FirstFor( slot.Start ), first, last );
					anyDates |= dates.Count > 0;
					var level = slot.Level?.Key;
					var existingDates = used[( slot.Start, slot.End )].Where( b => b.ProgramLevelKey == level || b.ProgramLevelKey is null ).Select( b => b.Date );
					var pending = series.Where( s => s.Start == slot.Start && s.End == slot.End && s.ProgramLevelKey == level ).SelectMany( s => s.SkippedDates );
					dates = [ .. dates.Except( existingDates ).Except( pending ) ];
					if ( dates.Count == 0 ) continue;
					var run = new BookingSeries
					{
						SiteId = program.SiteId, FirstDate = dates[ 0 ], LastDate = dates[ ^1 ], Weekdays = BookingDialog.DayFlag( dates[ 0 ] ),
						Start = slot.Start, End = slot.End, Type = BookingType.Program, SiteProgramId = program.Id, ProgramScheduleKey = schedule.Key,
						ProgramLevelKey = level, ProgramName = program.Name, ProgramSchedule = schedule.Name, ProgramLevel = slot.Level?.Name,
						PlannedCourts = [ .. numbers.Select( n => new SeriesCourt( n, slot.Start, slot.End ) ) ], CreatedBy = staff, CreatedAt = now
					};
					candidates.Add( ( run, dates ) );
				}
				if ( !anyDates ) return Error( "There are no upcoming classes on those dates." );
			}
			var holds = new Dictionary<(DateOnly Date, int Court, int Slot), BookingSeries>();
			var plans = new List<(BookingSeries Series, List<DateOnly> Free, List<DateOnly> Skipped)>();
			var conflicts = new List<Conflict>();
			foreach ( var (run, dates) in candidates )
			{
				var (free, blocked) = await CheckDatesAsync( db, program.Site, run, dates, holds );
				plans.Add( ( run, free, [ .. blocked.Select( s => s.Date ) ] ) );
				conflicts.AddRange( blocked.Select( s => new Conflict( s.Date, OpenTimes.Range( Minutes( run.Start ), Minutes( run.End ) ), s.Why ) ) );
			}
			var orderedConflicts = conflicts.OrderBy( c => c.Date ).ThenBy( c => c.Time ).ToList();
			if ( orderedConflicts.Count > 0 && !confirmed ) return new Result( 0, orderedConflicts, RequiresConfirmation: true );

			var added = new List<Booking>();
			foreach ( var (run, free, skipped) in plans )
			{
				if ( run.Id == 0 ) db.BookingSeries.Add( run );
				run.SkippedDates = skipped;
				added.AddRange( free.Select( d => MakeBooking( run, d, courts, staff, now ) ) );
			}
			db.Bookings.AddRange( added );
			await db.SaveChangesAsync();
			foreach ( var booking in added ) BookingHistory.Add( db, booking, HistoryAction.Added, null, BookingHistory.Snapshot( booking ), staff, now );
			await db.SaveChangesAsync();
			await transaction.CommitAsync();
			return new Result( added.Count, orderedConflicts );
		}
		catch ( DbUpdateException )
		{
			return Error( "Court availability changed while scheduling. Run the action again." );
		}

		DateOnly FirstFor( TimeOnly time ) => Minutes( time ) < currentSlot ? today.AddDays( 1 ) : today;
	}

	private static async Task<(List<DateOnly> Free, List<BookingRepeat.Skip> Blocked)> CheckDatesAsync( RtcDbContext db, Site site, BookingSeries run,
		IReadOnlyList<DateOnly> dates, Dictionary<(DateOnly Date, int Court, int Slot), BookingSeries> holds )
	{
		const int slotMinutes = BookingSegment.SlotMinutes;
		var stretches = run.PlannedCourts.GroupBy( c => ( c.Start, c.End ) )
			.Select( g => new BookingSave.Stretch( Minutes( g.Key.Start ), Minutes( g.Key.End ), [ .. g.Select( c => c.Number ) ] ) ).ToList();
		var unavailable = ( await BookingRepeat.SkipsAsync( db, site, dates, Minutes( run.Start ), Minutes( run.End ), stretches, [] ) ).ToDictionary( s => s.Date );
		var slots = ( from stretch in stretches
			from court in stretch.Courts
			from slot in Enumerable.Range( stretch.Start / slotMinutes, ( stretch.End - stretch.Start ) / slotMinutes )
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

	private static Booking MakeBooking( BookingSeries run, DateOnly date, IReadOnlyDictionary<int, Court> courts, string staff, DateTime now )
	{
		var booking = new Booking
		{
			Series = run, SiteId = run.SiteId, Date = date, Start = run.Start, End = run.End, Type = BookingType.Program,
			SiteProgramId = run.SiteProgramId, ProgramScheduleKey = run.ProgramScheduleKey, ProgramLevelKey = run.ProgramLevelKey,
			ProgramName = run.ProgramName, ProgramSchedule = run.ProgramSchedule, ProgramLevel = run.ProgramLevel,
			CourtDisplay = run.CourtDisplay, Notes = run.Notes, CreatedBy = staff, CreatedAt = now
		};
		foreach ( var planned in run.PlannedCourts )
		{
			var segment = new BookingSegment { Booking = booking, Court = courts[ planned.Number ], Start = planned.Start, End = planned.End };
			segment.FillSlots( date );
			booking.Segments.Add( segment );
		}
		return booking;
	}

	private static IEnumerable<WeeklyTime> WeeklyTimes( SiteProgram program, ProgramSchedule schedule ) =>
		from row in schedule.Hours
		from day in row.Days
		from cell in row.Cells
		from time in cell.Times
		group cell.LevelKey by ( day, time.Start, time.End ) into slot
		orderby slot.Key.day, slot.Key.Start, slot.Key.End
		let keys = slot.Distinct().ToArray()
		select new WeeklyTime( slot.Key.day, slot.Key.Start, slot.Key.End, program.Levels.Count > 1 && keys.Length == 1
			? program.Levels.FirstOrDefault( l => l.Key == keys[ 0 ] ) : null );

	private static List<DateOnly> Dates( ProgramSchedule schedule, DayOfWeek day, DateOnly today, DateOnly? first, DateOnly? last )
	{
		var sessions = schedule.Sessions.Count > 0 ? schedule.Sessions : [ new ProgramSession { Name = schedule.Name, Ranges = [ new DateRange { First = first!.Value, Last = last!.Value } ] } ];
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
	private static int Minutes( TimeOnly time ) => time.Hour * 60 + time.Minute;
	private static Result Error( string message ) => new( 0, [], message );
}
