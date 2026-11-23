namespace Rtc.Web.Pages.Admin.Programs;

/// <summary>What a program still needs before the public site can show it: a complete program has a level and a class time.</summary>
public static class ProgramChecks
{
	public static bool HasClassTimes( ProgramSchedule schedule ) => schedule.Hours.Any( r => r.Cells.Any( c => c.Times.Count > 0 ) );

	public static bool HasClassTimes( SiteProgram program ) => program.Schedules.Any( HasClassTimes );

	public static bool IsComplete( SiteProgram program ) => program.Levels.Count > 0 && HasClassTimes( program );

	/// <returns>"levels", "weekly hours" or both; empty when complete.</returns>
	public static IReadOnlyList<string> Missing( SiteProgram program ) =>
		[ .. new[] { program.Levels.Count == 0 ? "levels" : null, HasClassTimes( program ) ? null : "weekly hours" }.OfType<string>() ];

	/// <returns>The Programs list's callout lines for <paramref name="program"/>; empty when there's nothing to warn about.</returns>
	public static IReadOnlyList<string> Warnings( SiteProgram program )
	{
		var missing = Missing( program );
		var lines = new List<string>();

		if ( missing.Count > 0 )
		{
			lines.Add( $"Incomplete, so it stays Disabled: it has no {string.Join( " or ", missing )} yet." );
		}

		if ( HasClassTimes( program ) )
		{
			lines.AddRange( program.Schedules.Where( s => !HasClassTimes( s ) ).Select( s => $"The {s.Name} schedule has no class times, so the public page leaves it out." ) );
		}

		return lines;
	}
}
