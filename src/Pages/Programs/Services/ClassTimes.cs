namespace Rtc.Web.Pages.Programs;

/// <summary>A schedule's levels and weekly class times, a column per level that has times in it (RTC-07).</summary>
public static class ClassTimes
{
	/// <param name="Number">The level's place in the program, from 1, so it's the same on every schedule.</param>
	/// <param name="DescriptionHtml">Rendered; empty with none.</param>
	public sealed record Level( int Number, string Name, string DescriptionHtml );

	/// <param name="Span">"4:00-5:00", or "11:30am-1:00" when it crosses noon.</param>
	/// <param name="Meridiem">The end's "am" or "pm".</param>
	public sealed record Time( string Span, string Meridiem );

	/// <param name="Days">"Monday", "Mon-Thu".</param>
	/// <param name="Label">A special day's name, shown over its day; null on a weekly row.</param>
	/// <param name="Cells">One per column; an empty cell has no class.</param>
	public sealed record Row( string Days, string? Label, bool IsToday, IReadOnlyList<IReadOnlyList<Time>> Cells );

	/// <param name="ShowLevels">False for a single level with no description, whose ladder would only repeat the program's name.</param>
	/// <param name="Columns">"Beginner", "Adv Beginner"; "Time" for a one-level program.</param>
	/// <param name="Days">Every weekly row's days, "Mon-Thu", "Saturday"; empty with none. Special days are left out.</param>
	/// <param name="Hours">The weekly rows' earliest start to latest end, "5:30-7:30pm"; empty with none.</param>
	public sealed record View( IReadOnlyList<Level> Levels, bool ShowLevels, IReadOnlyList<string> Columns, IReadOnlyList<Row> Rows, string Days, string Hours );

	/// <summary>What <c>Shared/Public/_ClassTimes</c> shows: the levels and timetable, with the drop-ins' season line between them.</summary>
	/// <param name="SeasonLine"><see cref="Sessions.View.SeasonLine"/>.</param>
	/// <param name="AfterSessions">Whether a Sessions section sits above, which spaces the heading from it.</param>
	/// <param name="Caption">The timetable's hidden caption, "Junior Development (Evening) weekly class times".</param>
	/// <param name="ProgramName">Titles the special days' strip, "APD Special Days".</param>
	public sealed record Block( View Times, string? SeasonLine, bool AfterSessions, string Caption, string ProgramName );

	/// <param name="runsToday">Whether the schedule holds classes today (<see cref="RunsOn"/>), which marks today's row.</param>
	/// <param name="session">Leaves out the weekly classes it doesn't hold; null shows every class.</param>
	public static View For( SiteProgram program, ProgramSchedule schedule, ProgramSession? session, bool runsToday, DayOfWeek today, IReadOnlyDictionary<string, string?> values, string pathBase )
	{
		var hours = HoursRow.Held( schedule.Hours, session ).ToList();
		var used = schedule.Hours.SelectMany( h => h.Cells ).Where( c => c.Times.Count > 0 ).Select( c => c.LevelKey ).ToHashSet();

		var shown = program.Levels
			.Select( ( level, i ) => ( Level: level, Number: i + 1 ) )
			.Where( l => used.Count == 0 || used.Contains( l.Level.Key ) )
			.ToList();

		var levels = shown
			.Select( l => new Level(
				l.Number,
				l.Level.Name,
				string.IsNullOrWhiteSpace( l.Level.Description ) ? "" : StaffText.Render( l.Level.Description, values, false, pathBase ).Html
			) )
			.ToList();

		var rows = HoursRow.InOrder( hours.Where( h => h.Days.Count > 0 && h.Cells.Any( c => c.Times.Count > 0 ) ) )
			.Select( h => new Row(
				HoursRow.NameOf( h.Days.OrderBy( Weekday ) ),
				h.Label,
				runsToday && h.Days.Contains( today ),
				[ .. shown.Select( l => (IReadOnlyList<Time>)[ .. h.Cells
					.Where( c => c.LevelKey == l.Level.Key )
					.SelectMany( c => c.Times )
					.OrderBy( t => t.Start )
					.Select( Format ) ] ) ]
			) )
			.ToList();

		var classes = hours.Where( h => h.Label is null && h.Cells.Any( c => c.Times.Count > 0 ) ).ToList();
		var times = classes.SelectMany( h => h.Cells ).SelectMany( c => c.Times ).ToList();

		return new View(
			levels,
			!( levels.Count == 1 && levels[ 0 ].DescriptionHtml == "" ),
			program.Levels.Count == 1 ? [ "Time" ] : [ .. shown.Select( l => l.Level.MediumName ?? l.Level.Name ) ],
			rows,
			classes.Count == 0 ? "" : HoursRow.NameOf( classes.SelectMany( h => h.Days ).Distinct().OrderBy( Weekday ) ),
			times.Count == 0 ? "" : Span( times.Min( t => t.Start ), times.Max( t => t.End ) )
		);
	}

	/// <returns>True when the site is open on the day and one of the schedule's sessions runs then (skips left out); a schedule with no sessions runs whenever the site is open.</returns>
	public static bool RunsOn( ProgramSchedule schedule, SiteHours.Day day ) =>
		day.IsOpen && ( schedule.Sessions.Count == 0 || schedule.Sessions.Any( s =>
			s.Ranges.Any( r => r.First <= day.Date && r.Last >= day.Date ) && !s.Skips.Any( r => r.First <= day.Date && r.Last >= day.Date ) ) );

	private static int Weekday( DayOfWeek day ) => ( (int)day + 6 ) % 7;

	private static Time Format( TimeRange time )
	{
		var start = SiteHours.Clock( time.Start );
		var end = SiteHours.Clock( time.End );

		return start[ ^2.. ] == end[ ^2.. ]
			? new Time( $"{start[ ..^2 ]}-{end[ ..^2 ]}", end[ ^2.. ] )
			: new Time( $"{start}-{end[ ..^2 ]}", end[ ^2.. ] );
	}

	/// <returns>"5:30-7:30pm", "11:30am-1:00pm".</returns>
	internal static string Span( TimeOnly start, TimeOnly end )
	{
		var time = Format( new TimeRange { Start = start, End = end } );
		return time.Span + time.Meridiem;
	}
}
