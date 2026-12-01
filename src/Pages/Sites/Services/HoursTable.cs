namespace Rtc.Web.Pages.Sites;

/// <summary>A site's hours by season: the seasons of the year around today, each with its runs of days that share hours (RTC-04).</summary>
public static class HoursTable
{
	/// <param name="Days">"Daily", "Mon-Thu", "Fri", "Sat, Sun".</param>
	/// <param name="Times">"9:00am-12:00pm", one per range; empty when closed.</param>
	public sealed record Row( string Days, IReadOnlyList<string> Times );

	/// <param name="Dates">"Sep 1 - May 31".</param>
	/// <param name="IsNow">The season covering today.</param>
	/// <param name="Note">Staff's note for anything the rows can't say; null with none.</param>
	public sealed record Season( string Name, string Dates, bool IsNow, IReadOnlyList<Row> Rows, string? Note = null );

	/// <param name="seasons">The site's seasons.</param>
	/// <returns>Seasons ending within the last year or starting within the next, the latest of each name, in date order.</returns>
	public static IReadOnlyList<Season> For( IEnumerable<SiteSeason> seasons, ILookup<int, SeasonHours> hours, DateOnly today ) => [ ..
		seasons
			.Where( s => s.LastDate >= today.AddYears( -1 ) && s.FirstDate <= today.AddYears( 1 ) )
			.GroupBy( s => s.Name, StringComparer.OrdinalIgnoreCase )
			.Select( g => g.MaxBy( s => s.FirstDate )! )
			.OrderBy( s => s.FirstDate )
			.Select( s => new Season(
				s.Name,
				$"{s.FirstDate:MMM d} - {s.LastDate:MMM d}",
				s.FirstDate <= today && s.LastDate >= today,
				Rows( hours[ s.Id ] ),
				s.Note
			) )
	];

	private static IReadOnlyList<Row> Rows( IEnumerable<SeasonHours> rows )
	{
		var byDay = rows.ToLookup( h => h.Weekday );

		var sets = RateWindow.Week
			.Select( ( day, i ) => (
				Flag: day.Day,
				Times: (IReadOnlyList<string>)[ .. byDay[ (DayOfWeek)( ( i + 1 ) % 7 ) ]
					.OrderBy( h => h.Opens )
					.Select( h => $"{SiteHours.Clock( h.Opens )}-{SiteHours.Clock( h.Closes )}" ) ]
			) )
			.GroupBy( d => string.Join( "|", d.Times ) )
			.Select( g => new
			{
				Days = g.Aggregate( RateDays.None, ( all, d ) => all | d.Flag ),
				g.First().Times
			} )
			.OrderBy( s => s.Times.Count == 0 )
			.ThenBy( s => (int)s.Days & -(int)s.Days );

		return [ .. sets.Select( s => new Row( s.Days == AllWeek ? "Daily" : RateWindow.DayList( s.Days ), s.Times ) ) ];
	}

	private const RateDays AllWeek = RateDays.Monday | RateDays.Tuesday | RateDays.Wednesday | RateDays.Thursday | RateDays.Friday | RateDays.Saturday | RateDays.Sunday;
}
