namespace Rtc.Web.Pages.Admin.Seasons;

/// <summary>A season's <see cref="SeasonHours"/> rows as staff edit them: one row per open-close range, with every weekday it runs on.</summary>
public static class WeeklyHours
{
	public sealed record Row( IReadOnlyList<DayOfWeek> Days, TimeOnly Opens, TimeOnly Closes );

	/// <returns>Ranges in order of their first weekday (Monday first), then their opening time.</returns>
	public static IReadOnlyList<Row> Rows( IEnumerable<SeasonHours> hours ) => [ ..
		hours
			.GroupBy( h => ( h.Opens, h.Closes ) )
			.Select( g => new Row( [ .. g.Select( h => h.Weekday ).Distinct().OrderBy( MondayFirst ) ], g.Key.Opens, g.Key.Closes ) )
			.OrderBy( r => MondayFirst( r.Days[ 0 ] ) )
			.ThenBy( r => r.Opens )
	];

	/// <returns>One line per row: "Mon-Fri 6:00am-10:00pm", "Daily 8:00am-10:00pm"; "No hours" alone when there are none.</returns>
	public static IReadOnlyList<string> Lines( IEnumerable<SeasonHours> hours )
	{
		var rows = Rows( hours );

		return rows.Count == 0
			? [ "No hours" ]
			: [ .. rows.Select( r => $"{( r.Days.Count == 7 ? "Daily" : RateWindow.DayList( Flags( r.Days ) ) )} {SiteHours.Clock( r.Opens )}-{SiteHours.Clock( r.Closes )}" ) ];
	}

	/// <returns>One <see cref="SeasonHours"/> per weekday per row, sorted, for comparing with what's saved.</returns>
	public static IReadOnlyList<(DayOfWeek Day, TimeOnly Opens, TimeOnly Closes)> Expand( IEnumerable<Row> rows ) => [ ..
		rows
			.SelectMany( r => r.Days.Distinct().Select( d => ( Day: d, r.Opens, r.Closes ) ) )
			.OrderBy( h => MondayFirst( h.Day ) )
			.ThenBy( h => h.Opens )
	];

	public static int MondayFirst( DayOfWeek day ) => ( (int)day + 6 ) % 7;

	private static RateDays Flags( IEnumerable<DayOfWeek> days ) => days.Aggregate( RateDays.None, ( all, d ) => all | (RateDays)( 1 << MondayFirst( d ) ) );
}
