using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Courts;

namespace Rtc.Web.Pages.Admin.Programs;

internal static class AutoSchedule
{
	internal const string NoUpcomingClasses = "There are no upcoming classes on those dates.";
	internal const string UnalignedClasses = "The class times don't form a continuous block that starts and ends on the hour or half-hour.";

	internal sealed record Result( int Booked, IReadOnlyList<Conflict> Conflicts, string? Error = null, bool RequiresConfirmation = false, Status? State = null );
	internal sealed record Conflict( DateOnly Date, string Time, string Reason );
	internal sealed record WeeklyTime( DayOfWeek Day, TimeOnly Start, TimeOnly End );
	/// <summary>What's scheduled on its own in a schedule: a level's weekly rows, or one special day's times for that level.</summary>
	internal sealed record Choice( ProgramLevel Level, HoursRow? Special = null, DateOnly? StartsOn = null )
	{
		internal string? SpecialKey => Special?.Key;
		internal Choice Starting( IEnumerable<SpecialDayStart> starts ) =>
			this with { StartsOn = starts.SingleOrDefault( s => s.SpecialKey == SpecialKey && s.LevelKey == Level.Key )?.StartsOn };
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
	internal enum Status { Ready, Remaining, PreviouslySkipped, Complete }
	internal sealed record ClassBooking( int ProgramId, string? ScheduleKey, string? LevelKey, string? SpecialKey, DateOnly Date, TimeOnly Start, TimeOnly End,
		bool Cancelled, int? SeriesId, bool IsException, int[] Courts, bool IsSeriesOnly = false );
	internal sealed record Plan( IReadOnlyList<Occurrence> Missing, Status Status, string? Error );

	internal static IQueryable<Booking> ClassBookings( RtcDbContext db, int siteId ) =>
		db.Bookings.AsNoTracking().Where( b => b.SiteId == siteId && ( b.SiteProgramId != null && b.Type == BookingType.Program
			|| b.IsException && b.Series != null && b.Series.SiteProgramId != null && b.Series.Type == BookingType.Program ) );

	internal static async Task<List<ClassBooking>> LoadBookingsAsync( IQueryable<Booking> bookings, int? programId = null )
	{
		if ( programId is { } id ) bookings = bookings.Where( b => b.SiteProgramId == id || b.IsException && b.Series != null && b.Series.SiteProgramId == id );
		var rows = await bookings.Select( b => new
		{
			ProgramId = b.Type == BookingType.Program ? b.SiteProgramId : null,
			ExceptionProgramId = b.IsException && b.Series != null && b.Series.Type == BookingType.Program ? b.Series.SiteProgramId : null,
			b.ProgramScheduleKey, b.ProgramLevelKey, b.ProgramSpecialKey, b.Date, b.Start, b.End, b.CancelledAt, b.SeriesId,
			Courts = b.Segments.OrderBy( s => s.Court.Number ).Select( s => s.Court.Number ).ToArray()
		} ).ToListAsync();
		var found = new List<ClassBooking>();
		foreach ( var b in rows )
		{
			if ( b.ProgramId is { } actual && ( programId is null || programId == actual ) )
				found.Add( new( actual, b.ProgramScheduleKey, b.ProgramLevelKey, b.ProgramSpecialKey, b.Date, b.Start, b.End, b.CancelledAt != null, b.SeriesId, b.ExceptionProgramId == actual, b.Courts ) );
			if ( b.ExceptionProgramId is { } original && original != b.ProgramId && ( programId is null || programId == original ) )
				found.Add( new( original, null, null, null, b.Date, b.Start, b.End, b.CancelledAt != null, b.SeriesId, true, [], IsSeriesOnly: true ) );
		}
		return found;
	}

	internal static IQueryable<BookingSeries> UpcomingSeries( RtcDbContext db, int siteId, DateOnly today ) =>
		db.BookingSeries.Where( s => s.SiteId == siteId && s.Type == BookingType.Program && s.SiteProgramId != null
			&& ( s.LastDate >= today || db.Bookings.Any( b => b.SeriesId == s.Id && b.IsException && b.Date >= today ) ) );

	internal static async Task<DateRange> DefaultRangeAsync( RtcDbContext db, int siteId, DateOnly today )
	{
		var season = await db.SiteSeasons.AsNoTracking().Where( s => s.SiteId == siteId && s.LastDate >= today )
			.OrderBy( s => s.FirstDate ).FirstOrDefaultAsync();
		var first = season is not null && season.FirstDate > today ? season.FirstDate : today;
		return new DateRange { First = first, Last = season?.LastDate ?? first };
	}

	internal static Plan BuildPlan( IReadOnlyList<ScheduleWeek> weeks, ScheduleWeek week, Choice choice, DateOnly? first, DateOnly? last, DateTime now,
		IEnumerable<ClassBooking> bookings, IEnumerable<BookingSeries> series )
	{
		var ungrouped = week.Ungrouped.Where( choice.Is ).ToList();
		if ( ungrouped.Any( c => c.Time.End <= c.Time.Start ) ) return new( [], Status.Ready, "A class ends at or before it starts." );
		if ( ungrouped.Count > 0 ) return new( [], Status.Ready, UnalignedClasses );
		var times = week.Blocks.Where( choice.Is ).Select( b => b.Time ).ToList();
		if ( times.Count == 0 ) return new( [], Status.Ready, "Add weekly hours for this level first." );

		var dates = times.SelectMany( slot => Dates( week.Schedule, slot.Day, FirstDay( slot, now ), first, last )
			.Select( date => new Occurrence( slot, date ) ) ).Where( o => choice.StartsOn is not { } start || o.Date >= start )
			.OrderBy( o => o.Date ).ThenBy( o => o.Time.Start ).ToList();
		if ( dates.Count == 0 ) return new( [], Status.Ready, NoUpcomingClasses );

		var upcoming = bookings.Where( b => b.Date >= DateOnly.FromDateTime( now ) ).ToList();
		var booked = MatchingBookings( weeks, week, choice, upcoming ).Select( b => ScheduledOccurrence( b.Date, b.Start, b.End ) ).ToHashSet();
		var seriesById = series.ToDictionary( s => s.Id );
		foreach ( var booking in upcoming.Where( b => b.IsException && b.SeriesId is not null ) )
		{
			if ( seriesById.TryGetValue( booking.SeriesId!.Value, out var rule ) && rule.FirstDate <= booking.Date
				&& rule.Weekdays.HasFlag( BookingDialog.DayFlag( booking.Date ) ) )
			{
				booked.Add( ScheduledOccurrence( booking.Date, rule.Start, rule.End ) );
			}
		}
		var missing = dates.Where( d => !booked.Contains( d ) ).ToList();
		if ( missing.Count == 0 ) return new( missing, Status.Complete, null );
		var missingSet = missing.ToHashSet();
		var skipped = series.Any( s => s.SkippedDates.Any( d => missingSet.Contains( ScheduledOccurrence( d, s.Start, s.End ) ) ) );
		return new( missing, skipped ? Status.PreviouslySkipped : missing.Count < dates.Count ? Status.Remaining : Status.Ready, null );
	}

	internal static bool HasUnbookedUnalignedStart( IReadOnlyList<ScheduleWeek> weeks, bool singleLevel, DateOnly first, DateOnly last, DateTime now,
		IEnumerable<ClassBooking> bookings )
	{
		var starts = ( from week in weeks
			from lesson in week.Ungrouped
			let time = lesson.Time
			where time.End > time.Start && QuarterHour( time.Start ) && QuarterHour( time.End )
			let dates = Dates( week.Schedule, time.Day, FirstDay( time, now ), first, last )
			where dates.Count > 0
			orderby dates[ 0 ], time.Start
			select ( week.Schedule, Lesson: lesson, Date: dates[ 0 ] ) ).ToList();
		if ( starts.Count == 0 ) return false;

		var earliest = starts[ 0 ];
		var onDate = bookings.Where( b => b.Date == earliest.Date && !b.Cancelled && !b.IsSeriesOnly ).ToList();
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

	internal static int[] SuggestedCourts( IReadOnlyList<ScheduleWeek> weeks, ScheduleWeek week, Choice choice, Occurrence first,
		IEnumerable<ClassBooking> bookings, IEnumerable<BookingSeries> series )
	{
		var pending = series.FirstOrDefault( s => s.Start == first.Time.Start && s.End == first.Time.End && s.SkippedDates.Contains( first.Date ) );
		if ( pending is not null ) return [ .. pending.PlannedCourts.Select( c => c.Number ).Distinct().Order() ];

		var booked = MatchingBookings( weeks, week, choice, bookings ).Where( b => b.Courts.Length > 0 )
			.OrderBy( b => b.IsException )
			.ThenByDescending( b => b.Date.DayOfWeek == first.Time.Day && b.Start == first.Time.Start && b.End == first.Time.End )
			.ThenBy( b => Math.Abs( b.Date.DayNumber - first.Date.DayNumber ) ).ThenByDescending( b => b.Date ).FirstOrDefault();
		return booked?.Courts ?? [];
	}

	internal static IEnumerable<BookingSeries> ForChoice( SiteProgram program, ProgramSchedule schedule, Choice choice, IEnumerable<BookingSeries> series ) =>
		series.Where( s => ( s.ProgramScheduleKey == schedule.Key || s.ProgramScheduleKey is null && program.Schedules.Count == 1 )
			&& ( s.ProgramLevelKey == choice.Level.Key || s.ProgramLevelKey is null && program.Levels.Count == 1 )
			&& s.ProgramSpecialKey == choice.SpecialKey );

	internal static async Task<Result> RunAsync( RtcDbContext db, SiteProgram program, ProgramSchedule schedule, Choice choice, int[]? courtNumbers,
		DateOnly? first, DateOnly? last, bool confirmed, string staff, DateTime now )
	{
		var level = choice.Level;
		var today = DateOnly.FromDateTime( now );
		await using var transaction = await db.Database.BeginTransactionAsync();
		var courts = await db.Courts.Where( c => c.SiteId == program.SiteId && c.Active ).ToDictionaryAsync( c => c.Number );
		try
		{
			if ( await RangeErrorAsync( db, program, schedule, today, first, last ) is { } rangeError ) return Error( rangeError );
			var scopeFirst = await SeriesScopeStartAsync( db, program.SiteId, schedule, first, today );
			var series = ForChoice( program, schedule, choice, await UpcomingSeries( db, program.SiteId, scopeFirst < today ? scopeFirst : today )
				.Where( s => s.SiteProgramId == program.Id ).ToListAsync() ).ToList();
			var classBookings = ClassBookings( db, program.SiteId ).Where( b => b.Date >= today );
			var bookings = await LoadBookingsAsync( classBookings, program.Id );
			var weeks = Weeks( program );
			var week = weeks.Single( w => w.Schedule.Key == schedule.Key );
			var plan = BuildPlan( weeks, week, choice, first, last, now, bookings, series );
			if ( plan.Error is { } planError ) return Error( planError );
			var savedStart = await db.SpecialDayStarts.SingleOrDefaultAsync( s => s.SiteProgramId == program.Id && s.SpecialKey == choice.SpecialKey && s.LevelKey == level.Key );
			var startChanged = savedStart?.StartsOn != choice.StartsOn;
			// A new start date can leave nothing to book and still has to be saved, with no courts chosen.
			if ( ( plan.Missing.Count > 0 || !startChanged ) && ( courtNumbers is not { Length: > 0 } || courtNumbers.Any( c => !courts.ContainsKey( c ) ) ) )
				return Error( "Choose one or more active courts at this site." );
			var seriesIds = series.Select( s => s.Id ).ToArray();
			var bookedCourts = ( await ClassBookings( db, program.SiteId ).Where( b => b.SeriesId != null && seriesIds.Contains( b.SeriesId.Value )
				&& !b.IsException && b.CancelledAt == null && !b.MovedInside )
				.Select( b => new { Id = b.SeriesId!.Value, Courts = b.Segments.OrderBy( s => s.Court.Number )
					.Select( s => new SeriesCourt( s.Court.Number, s.Start, s.End ) ).ToList() } ).ToListAsync() ).ToLookup( b => b.Id, b => b.Courts );
			var numbers = ( courtNumbers ?? [] ).Distinct().Order().ToArray();
			var holds = new Dictionary<(DateOnly Date, int Court, int Slot), BookingSeries>();
			var plans = new List<(BookingSeries Series, DateOnly LastDate, List<SeriesCourt> Courts, List<DateOnly> Free, List<DateOnly> Skipped)>();
			var conflicts = new List<Conflict>();
			var blocks = week.Blocks.Where( choice.Is ).ToDictionary( b => b.Time );
			foreach ( var group in plan.Missing.OrderBy( o => o.Time.Day ).ThenBy( o => o.Time.Start ).ThenBy( o => o.Time.End ).GroupBy( o => o.Time ) )
			{
				var slot = group.Key;
				var plannedCourts = numbers.Select( n => new SeriesCourt( n, slot.Start, slot.End ) ).ToList();
				var sameTime = series.Where( s => s.Start == slot.Start && s.End == slot.End ).ToList();
				var skippedBy = ( from run in sameTime
					from date in run.SkippedDates
					select ( Date: date, Series: run ) ).ToLookup( x => x.Date, x => x.Series );
				var lastDate = group.Max( o => o.Date );
				var candidates = sameTime.Where( s => s.Weekdays == BookingDialog.DayFlag( lastDate ) && s.LastDate >= scopeFirst && s.FirstDate <= lastDate ).Take( 2 ).ToArray();
				var extend = candidates is [var sole] && sole.LastDate < lastDate && SameCourts( sole, bookedCourts[ sole.Id ], plannedCourts ) ? sole : null;
				foreach ( var datesBySeries in group.GroupBy( o => Target( o.Date ) ) )
				{
					var dates = datesBySeries.Select( o => o.Date ).ToList();
					var namedLevel = program.Levels.Count > 1 ? level : null;
					var run = datesBySeries.Key ?? new BookingSeries
					{
						SiteId = program.SiteId, FirstDate = dates[ 0 ], LastDate = dates[ ^1 ], Weekdays = BookingDialog.DayFlag( dates[ 0 ] ),
						Start = slot.Start, End = slot.End, Type = BookingType.Program, SiteProgramId = program.Id, ProgramScheduleKey = schedule.Key,
						ProgramLevelKey = namedLevel?.Key, ProgramName = program.Name, ProgramSchedule = schedule.Name, ProgramLevel = namedLevel?.Name,
						ProgramSpecialKey = choice.SpecialKey, ProgramSpecial = choice.Special?.Label,
						CourtDisplay = blocks[ slot ].CourtDisplay, PlannedCourts = plannedCourts, CreatedBy = staff, CreatedAt = now
					};
					var (free, blocked) = await CheckDatesAsync( db, program.Site, run, plannedCourts, dates, holds );
					plans.Add( ( run, dates[ ^1 ], plannedCourts, free, [ .. blocked.Select( s => s.Date ) ] ) );
					conflicts.AddRange( blocked.Select( s => new Conflict( s.Date, OpenTimes.Range( Minutes( run.Start ), Minutes( run.End ) ), s.Why ) ) );
				}

				BookingSeries? Target( DateOnly date )
				{
					var pending = skippedBy[ date ].Take( 2 ).ToArray();
					if ( pending.Length > 0 )
						return pending is [var original] && original.PlannedCourts.OrderBy( c => c.Number ).SequenceEqual( plannedCourts ) ? original : null;
					return extend is not null && date > extend.LastDate ? extend : null;
				}
			}
			var orderedConflicts = conflicts.OrderBy( c => c.Date ).ThenBy( c => c.Time ).ToList();
			if ( orderedConflicts.Count > 0 && !confirmed ) return new Result( 0, orderedConflicts, RequiresConfirmation: true );

			var attempted = plan.Missing.ToHashSet();
			foreach ( var run in series.Where( s => s.SkippedDates.Count > 0 ) )
			{
				run.SkippedDates = [ .. run.SkippedDates.Where( d => !attempted.Contains( ScheduledOccurrence( d, run.Start, run.End ) ) ) ];
			}
			var added = new List<Booking>();
			foreach ( var (run, lastDate, plannedCourts, free, skipped) in plans )
			{
				if ( run.Id == 0 ) db.BookingSeries.Add( run );
				if ( lastDate > run.LastDate ) run.LastDate = lastDate;
				if ( run.PlannedCourts.Count == 0 ) run.PlannedCourts = plannedCourts;
				run.ProgramScheduleKey ??= schedule.Key;
				run.ProgramSchedule ??= schedule.Name;
				run.SkippedDates = [ .. run.SkippedDates.Concat( skipped ).Order() ];
				added.AddRange( free.Select( d => MakeBooking( run, d, courts, staff, now ) ) );
			}
			db.Bookings.AddRange( added );
			if ( startChanged )
			{
				if ( choice.StartsOn is not { } startsOn ) db.SpecialDayStarts.Remove( savedStart! );
				else if ( savedStart is not null ) savedStart.StartsOn = startsOn;
				else db.SpecialDayStarts.Add( new SpecialDayStart { SiteProgramId = program.Id, SpecialKey = choice.SpecialKey!, LevelKey = level.Key, StartsOn = startsOn } );
			}
			await db.SaveChangesAsync();
			foreach ( var booking in added ) BookingHistory.Add( db, booking, HistoryAction.Added, null, BookingHistory.Snapshot( booking ), staff, now );
			await db.SaveChangesAsync();

			var defaultRange = schedule.Sessions.Count == 0 ? await DefaultRangeAsync( db, program.SiteId, today ) : null;
			var state = BuildPlan( weeks, week, choice, defaultRange?.First, defaultRange?.Last, now,
				await LoadBookingsAsync( classBookings, program.Id ), series.Concat( plans.Select( p => p.Series ) ).Distinct() ).Status;
			await transaction.CommitAsync();
			return new Result( added.Count, orderedConflicts, State: state );
		}
		catch ( DbUpdateException )
		{
			return Error( "Court availability changed while scheduling. Run the action again." );
		}
	}

	private static async Task<DateOnly> SeriesScopeStartAsync( RtcDbContext db, int siteId, ProgramSchedule schedule, DateOnly? first, DateOnly today )
	{
		if ( schedule.Sessions.Count > 0 )
			return schedule.Sessions.SelectMany( s => s.Ranges ).Select( r => (DateOnly?)r.First ).Min() ?? today;
		return await db.SiteSeasons.AsNoTracking().Where( s => s.SiteId == siteId && s.FirstDate <= first && s.LastDate >= first )
			.OrderByDescending( s => s.FirstDate ).Select( s => (DateOnly?)s.FirstDate ).FirstOrDefaultAsync() ?? first!.Value;
	}

	private static bool SameCourts( BookingSeries run, IEnumerable<List<SeriesCourt>> booked, IReadOnlyList<SeriesCourt> selected )
	{
		var assignments = booked.ToList();
		var planned = run.PlannedCourts;
		return ( planned.Count > 0 || assignments.Count > 0 ) && ( planned.Count == 0 || planned.OrderBy( c => c.Number ).SequenceEqual( selected ) )
			&& assignments.All( courts => courts.SequenceEqual( selected ) );
	}

	private static async Task<(List<DateOnly> Free, List<BookingRepeat.Skip> Blocked)> CheckDatesAsync( RtcDbContext db, Site site, BookingSeries run,
		IReadOnlyList<SeriesCourt> plannedCourts, IReadOnlyList<DateOnly> dates, Dictionary<(DateOnly Date, int Court, int Slot), BookingSeries> holds )
	{
		const int slotMinutes = BookingSegment.SlotMinutes;
		var stretches = plannedCourts.GroupBy( c => ( c.Start, c.End ) )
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
			ProgramSpecialKey = run.ProgramSpecialKey, ProgramSpecial = run.ProgramSpecial, CourtDisplay = run.CourtDisplay, Notes = run.Notes, CreatedBy = staff, CreatedAt = now
		};
		foreach ( var planned in run.PlannedCourts )
		{
			var segment = new BookingSegment { Booking = booking, Court = courts[ planned.Number ], Start = planned.Start, End = planned.End };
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

	private static Occurrence ScheduledOccurrence( DateOnly date, TimeOnly start, TimeOnly end ) => new( new( date.DayOfWeek, start, end ), date );

	private static DateOnly FirstDay( WeeklyTime time, DateTime now ) =>
		DateOnly.FromDateTime( Minutes( time.Start ) < BookingDialog.CurrentSlot( now ) ? now.AddDays( 1 ) : now );

	private static IEnumerable<ClassBooking> MatchingBookings( IReadOnlyList<ScheduleWeek> weeks, ScheduleWeek week, Choice choice, IEnumerable<ClassBooking> bookings )
	{
		var choices = ( from option in weeks
			from block in option.Blocks
			select ( option.Schedule, Level: block.Classes[ 0 ].Level.Key, SpecialKey: block.Classes[ 0 ].Special?.Key, block.Time ) ).ToLookup( c => c.Time );
		foreach ( var booking in bookings )
		{
			if ( booking.IsSeriesOnly ) continue;
			var time = new WeeklyTime( booking.Date.DayOfWeek, booking.Start, booking.End );
			var matches = choices[ time ].Where( c => ( booking.ScheduleKey is null || c.Schedule.Key == booking.ScheduleKey )
				&& ( booking.LevelKey is null || c.Level == booking.LevelKey )
				&& c.SpecialKey == booking.SpecialKey
				&& ( booking.ScheduleKey is not null || c.Schedule.Sessions.Count == 0 || c.Schedule.Sessions.Any( s =>
					s.Ranges.Any( r => r.First <= booking.Date && booking.Date <= r.Last )
					&& !s.Skips.Any( r => r.First <= booking.Date && booking.Date <= r.Last ) ) ) )
				.Take( 2 ).ToList();
			if ( matches.Count == 1 && matches[ 0 ].Schedule.Key == week.Schedule.Key && matches[ 0 ].Level == choice.Level.Key && matches[ 0 ].SpecialKey == choice.SpecialKey ) yield return booking;
		}
	}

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
	private static bool QuarterHour( TimeOnly time ) => time.Ticks % ( TimeSpan.TicksPerMinute * 15 ) == 0;
	internal static string Range( WeeklyTime time ) => OpenTimes.Range( Minutes( time.Start ), Minutes( time.End ) );
	private static int Minutes( TimeOnly time ) => time.Hour * 60 + time.Minute;
	private static Result Error( string message ) => new( 0, [], message );
}
