using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Programs;
using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.Admin.Reports;

public sealed class ProgramCourtsModel( RtcDbContext db, TimeProvider time ) : PageModel
{
	public const string Title = "Program Court Assignments";

	public sealed record CourtAssignment( string Text, bool Missing = false, bool Partial = false );
	public sealed record WeeklySlot( TimeOnly Start, TimeOnly End, DateOnly NextDate, CourtAssignment Courts, bool Changes, bool LaterMissing );
	public sealed record WeeklyRow( string Days, string? Special, IReadOnlyList<WeeklySlot[]> Cells );
	public sealed record CourtException( string? Level, string? Special, TimeOnly Start, TimeOnly End,
		CourtAssignment Courts, bool OutsideWeeklyHours, IReadOnlyList<DateOnly> Dates );
	public sealed record SessionRows( string SiteCode, string SiteName, int ProgramId, string Program, string? Schedule,
		string? Session, IReadOnlyList<DateRange> Ranges, IReadOnlyList<string> Levels, IReadOnlyList<WeeklyRow> Week,
		IReadOnlyList<CourtException> Exceptions, bool HasAssignments );

	private sealed record CourtTime( int Number, TimeOnly Start, TimeOnly End );
	private sealed record ClassRow( DateOnly Date, TimeOnly Start, TimeOnly End, string? LevelKey, string? Level,
		string? SpecialKey, string? Special, CourtAssignment Courts, bool OutsideWeeklyHours );

	private sealed record Assignment( int Id, int ProgramId, string? ScheduleKey, string? LevelKey, string? Level,
		string? SpecialKey, string? Special, DateOnly Date, TimeOnly Start, TimeOnly End, CourtTime[] Courts );

	public IReadOnlyList<SessionRows> Sessions { get; private set; } = [];

	/// <summary>The day the report starts from; null for today.</summary>
	[BindProperty( SupportsGet = true )]
	public DateOnly? AsOf { get; set; }

	/// <summary>Each program's session after the one running on the As Of day (or the next season), instead of the current one.</summary>
	[BindProperty( SupportsGet = true )]
	public bool Next { get; set; }

	public DateOnly Today { get; private set; }

	public async Task OnGetAsync()
	{
		var now = ClubTime.Now( time );
		Today = DateOnly.FromDateTime( now );
		if ( AsOf <= Today ) AsOf = null;
		var today = AsOf ?? Today;
		if ( AsOf is not null ) now = today.ToDateTime( TimeOnly.MinValue );
		var programs = await db.SitePrograms.AsNoTracking().Include( p => p.Site )
			.Where( p => p.Active && !p.IsDeleted )
			.OrderBy( p => p.SiteId ).ThenBy( p => p.Group ).ThenBy( p => p.Sort ).ThenBy( p => p.Name )
			.ToListAsync();
		var seasons = ( await db.SiteSeasons.AsNoTracking().Where( s => s.LastDate >= today )
			.OrderBy( s => s.FirstDate ).ToListAsync() ).ToLookup( s => s.SiteId );

		var sessions = ( from program in programs
			from week in AutoSchedule.Weeks( program )
			from session in Next ? NextSessions( week.Schedule, seasons[ program.SiteId ], today ) : CurrentSessions( week.Schedule, seasons[ program.SiteId ].FirstOrDefault(), today )
			select ( Program: program, Week: week, Session: session ) ).ToList();
		if ( sessions.Count == 0 ) return;

		var last = sessions.Max( s => s.Session.Ranges.Max( r => r.Last ) );
		var start = TimeOnly.FromDateTime( now );
		var bookings = ( await db.Bookings.AsNoTracking()
			.Where( b => b.Type == BookingType.Program && !b.MovedInside && b.SiteProgramId != null
				&& b.Date >= today && b.Date <= last && ( b.Date != today || b.End > start ) && b.Segments.Any() )
			.Select( b => new Assignment( b.Id, b.SiteProgramId!.Value, b.ProgramScheduleKey, b.ProgramLevelKey, b.ProgramLevel,
				b.ProgramSpecialKey, b.ProgramSpecial, b.Date, b.Start, b.End,
				b.Segments.Select( s => new CourtTime( s.Court.Number, s.Start, s.End ) ).ToArray() ) )
			.ToListAsync() ).ToLookup( b => b.ProgramId );

		Sessions = [ .. sessions.Select( s => Rows( s.Program, s.Week, s.Session, today, start, bookings[ s.Program.Id ] ) ) ];
	}

	private static IEnumerable<ProgramSession> CurrentSessions( ProgramSchedule schedule, SiteSeason? season, DateOnly today )
	{
		if ( schedule.Sessions.Count == 0 )
			return season is null ? [] : AutoSchedule.Sessions( schedule, season.FirstDate, season.LastDate );

		var upcoming = AutoSchedule.UpcomingSessions( schedule, today ).Select( s => s.Session )
			.OrderBy( s => s.Ranges.Min( r => r.First ) ).ToList();
		var current = upcoming.Where( s => s.Ranges.Min( r => r.First ) <= today ).ToList();
		return current.Count > 0 ? current : upcoming.Take( 1 );
	}

	/// <returns>The first session that starts after <paramref name="today"/>; with no sessions, the first season that does.</returns>
	private static IEnumerable<ProgramSession> NextSessions( ProgramSchedule schedule, IEnumerable<SiteSeason> seasons, DateOnly today )
	{
		if ( schedule.Sessions.Count == 0 )
			return seasons.FirstOrDefault( s => s.FirstDate > today ) is { } season ? AutoSchedule.Sessions( schedule, season.FirstDate, season.LastDate ) : [];

		return AutoSchedule.UpcomingSessions( schedule, today ).Select( s => s.Session )
			.Where( s => s.Ranges.Min( r => r.First ) > today )
			.OrderBy( s => s.Ranges.Min( r => r.First ) ).Take( 1 );
	}

	private static SessionRows Rows( SiteProgram program, AutoSchedule.ScheduleWeek week, ProgramSession session,
		DateOnly today, TimeOnly now, IEnumerable<Assignment> bookings )
	{
		var first = session.Ranges.Min( r => r.First );
		var last = session.Ranges.Max( r => r.Last );
		var booked = bookings.Where( b => b.Date >= first && b.Date <= last
			&& ( b.ScheduleKey == week.Schedule.Key || b.ScheduleKey is null && program.Schedules.Count == 1 ) ).ToLookup( b => b.Date );
		var matched = new HashSet<int>();
		var classes = new List<ClassRow>();

		foreach ( var block in week.Blocks.Concat( week.Ungrouped.Select( c => new AutoSchedule.WeeklyBlock( c.Time, [ c ] ) ) ) )
		{
			var lead = block.Classes[ 0 ];
			foreach ( var lesson in block.Classes )
			{
				var time = lesson.Time;
				if ( time.End <= time.Start || !lesson.HeldIn( session ) ) continue;

				var dates = AutoSchedule.Dates( [ session ], time.Day, time.End > now ? today : today.AddDays( 1 ) );
				foreach ( var date in dates )
				{
					var holds = booked[ date ].Where( b => b.SpecialKey == lesson.Special?.Key
						&& ( b.LevelKey == lesson.Level.Key || b.LevelKey is null && program.Levels.Count == 1
							|| b.LevelKey == lead.Level.Key && b.Start <= block.Time.Start && b.End >= block.Time.End ) );
					var courts = new List<CourtTime>();
					foreach ( var booking in holds )
					{
						var overlaps = booking.Courts.Where( c => c.Start < time.End && c.End > time.Start )
							.Select( c => new CourtTime( c.Number, c.Start > time.Start ? c.Start : time.Start, c.End < time.End ? c.End : time.End ) )
							.ToList();
						if ( overlaps.Count == 0 ) continue;

						matched.Add( booking.Id );
						courts.AddRange( overlaps );
					}

					classes.Add( new ClassRow( date, time.Start, time.End, lesson.Level.Key, lesson.Level.Name,
						lesson.Special?.Key, lesson.Special?.Label, Describe( time.Start, time.End, courts ), false ) );
				}
			}
		}

		foreach ( var extra in booked.SelectMany( b => b ).Where( b => !matched.Contains( b.Id ) ) )
			classes.Add( new ClassRow( extra.Date, extra.Start, extra.End, extra.LevelKey, extra.Level, extra.SpecialKey, extra.Special,
				Describe( extra.Start, extra.End, extra.Courts ), true ) );

		var hasAssignments = classes.Any( c => !c.Courts.Missing );
		var planned = classes.Where( c => !c.OutsideWeeklyHours ).ToList();
		var activeLevels = planned.Select( c => c.LevelKey ).ToHashSet();
		var levels = program.Levels.Where( l => activeLevels.Contains( l.Key ) ).ToList();
		var exceptions = classes.Where( c => c.OutsideWeeklyHours ).ToList();
		var rows = WeeklyRows( planned, levels, exceptions );
		var headings = levels.Select( l => levels.Count == 1 && ( l.Name == "Default" || l.Name == program.Name ) ? "Hours and Courts" : l.Name ).ToList();

		return new SessionRows( program.Site.Code, PublicLayout.ShortName( program.Site ), program.Id, program.Name,
			program.Schedules.Count == 1 ? null : week.Schedule.Name, week.Schedule.Sessions.Count == 0 ? null : session.Name, session.Ranges,
			headings, rows, GroupExceptions( exceptions ), hasAssignments );
	}

	private static IReadOnlyList<WeeklyRow> WeeklyRows( List<ClassRow> planned, List<ProgramLevel> levels, List<ClassRow> exceptions )
	{
		var weekdays = planned.GroupBy( c => ( Day: c.Date.DayOfWeek, c.SpecialKey, c.Special ) )
			.OrderBy( g => g.Key.SpecialKey is not null ).ThenBy( g => AutoSchedule.Weekday( g.Key.Day ) ).ThenBy( g => g.Key.Special );
		var rows = new List<(DayOfWeek Day, string? SpecialKey, string? Special, WeeklySlot[][] Cells)>();
		foreach ( var day in weekdays )
		{
			var byLevel = day.ToLookup( c => c.LevelKey );
			var cells = levels.Select( l => byLevel[ l.Key ].GroupBy( c => ( c.Start, c.End ) )
				.OrderBy( g => g.Key.Start ).ThenBy( g => g.Key.End )
				.Select( g => NextSlot( g, exceptions ) ).ToArray() ).ToArray();
			rows.Add( ( day.Key.Day, day.Key.SpecialKey, day.Key.Special, cells ) );
		}

		return [ .. rows.GroupBy( r => ( r.SpecialKey, r.Special, Pattern: WeekPattern( r.Cells ) ) )
			.Select( group =>
			{
				var identical = group.ToList();
				var cells = identical[ 0 ].Cells.Select( ( cell, column ) => cell.Select( ( slot, index ) =>
				{
					var sameSlot = identical.Select( row => row.Cells[ column ][ index ] ).ToList();
					return slot with
					{
						NextDate = sameSlot.Min( s => s.NextDate ),
						Changes = sameSlot.Any( s => s.Changes ),
						LaterMissing = sameSlot.Any( s => s.LaterMissing )
					};
				} ).ToArray() ).ToList();
				var days = identical.Count == 1 ? RateWindow.Week[ AutoSchedule.Weekday( identical[ 0 ].Day ) ].Name
					: HoursRow.NameOf( identical.Select( r => r.Day ) ).Replace( ", ", "/" );
				return new WeeklyRow( days, group.Key.Special, cells );
			} ) ];
	}

	private static string WeekPattern( WeeklySlot[][] cells ) =>
		string.Join( "|", cells.Select( cell => string.Join( ";",
			cell.Select( slot => $"{slot.Start.Ticks},{slot.End.Ticks},{slot.Courts.Partial},{slot.Courts.Text}" ) ) ) );

	private static WeeklySlot NextSlot( IEnumerable<ClassRow> occurrences, List<ClassRow> exceptions )
	{
		var dates = occurrences.OrderBy( c => c.Date ).ToList();
		var next = dates[ 0 ];
		var changes = dates.Skip( 1 ).Where( c => c.Courts != next.Courts ).ToList();
		var hasAssignments = dates.Any( c => !c.Courts.Missing );
		exceptions.AddRange( dates.Where( c => c.Courts.Partial || c.Courts != next.Courts || ( c.Courts.Missing && hasAssignments ) ) );

		return new WeeklySlot( next.Start, next.End, next.Date, next.Courts, changes.Count > 0, changes.Any( c => c.Courts.Missing ) );
	}

	private static IReadOnlyList<CourtException> GroupExceptions( IEnumerable<ClassRow> exceptions ) =>
		[ .. exceptions.GroupBy( c => ( c.Level, c.Special, c.Start, c.End, c.Courts, c.OutsideWeeklyHours ) )
			.OrderByDescending( g => g.Key.Courts.Missing ).ThenBy( g => g.Min( c => c.Date ) ).ThenBy( g => g.Key.Start )
			.Select( g => new CourtException( g.Key.Level, g.Key.Special, g.Key.Start, g.Key.End, g.Key.Courts, g.Key.OutsideWeeklyHours,
				[ .. g.Select( c => c.Date ).Distinct().Order() ] ) ) ];

	private static CourtAssignment Describe( TimeOnly start, TimeOnly end, IEnumerable<CourtTime> courts )
	{
		var stretches = courts.Distinct().OrderBy( c => c.Start ).ThenBy( c => c.End ).ThenBy( c => c.Number ).ToList();
		if ( stretches.Count == 0 ) return new CourtAssignment( "No court assigned", Missing: true );

		var through = start;
		foreach ( var stretch in stretches )
		{
			if ( stretch.Start > through ) break;
			if ( stretch.End > through ) through = stretch.End;
		}

		var text = string.Join( " / ", stretches.GroupBy( c => ( c.Start, c.End ) ).Select( stretch =>
		{
			var numbers = stretch.Select( c => c.Number ).ToArray();
			var label = numbers.Length == 1 ? $"Court {numbers[ 0 ]}"
				: numbers[ ^1 ] - numbers[ 0 ] == numbers.Length - 1 ? $"Courts {numbers[ 0 ]}-{numbers[ ^1 ]}"
				: $"Courts {string.Join( ", ", numbers )}";
			return stretch.Key == ( start, end ) ? label : $"{label} ({Hours( stretch.Key.Start, stretch.Key.End )})";
		} ) );
		return new CourtAssignment( text, Partial: through < end );
	}

	public static string OutsideHoursDates( IReadOnlyList<DateOnly> dates )
	{
		var first = dates[ 0 ];
		var last = dates[ ^1 ];
		if ( first == last ) return first.ToString( "ddd, MMM d" );

		var days = dates.Select( date => date.DayOfWeek ).ToHashSet();
		var expected = Enumerable.Range( first.DayNumber, last.DayNumber - first.DayNumber + 1 )
			.Count( day => days.Contains( DateOnly.FromDayNumber( day ).DayOfWeek ) );
		var summary = $"{HoursRow.NameOf( days )} {first:MMM d}-{last:MMM d}";
		return expected == dates.Count ? summary : $"{summary} ({dates.Count} dates)";
	}

	public static string Hours( TimeOnly start, TimeOnly end ) =>
		Rtc.Web.Pages.Courts.OpenTimes.Range( start.Hour * 60 + start.Minute, end.Hour * 60 + end.Minute );
}
