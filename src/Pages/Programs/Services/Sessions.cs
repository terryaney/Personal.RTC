using System.Globalization;
using System.Text.RegularExpressions;

namespace Rtc.Web.Pages.Programs;

/// <summary>A schedule's Sessions: a timeline and a table, or one season line for a schedule with no sessions (RTC-01).</summary>
public static partial class Sessions
{
	/// <param name="Left">A CSS length, "12.5%".</param>
	public sealed record Tick( string Left, string Month );

	/// <param name="Style">The bar's CSS left and width.</param>
	/// <param name="Title">The session's name and dates, one range a line.</param>
	public sealed record Bar( string Style, bool IsNow, string Title );

	/// <param name="Left">A CSS length, "12.5%".</param>
	/// <param name="Text">"Session 2", or "S2" when more than four sessions share the ruler.</param>
	public sealed record Tag( string Left, string Text, bool IsNow );

	/// <param name="Dates">One line per range: "Nov 2 - Nov 21", "Sep 7".</param>
	/// <param name="Skips">"Skips Sep 7, Nov 23-28"; null with none.</param>
	/// <param name="NotesHtml">The session's notes, rendered; empty with none.</param>
	public sealed record Row( string Name, bool IsNow, IReadOnlyList<string> Dates, string? Skips, string NotesHtml );

	/// <param name="Today">The today marker's CSS left; null when today is outside the sessions.</param>
	/// <param name="TodayText">"Today, November 25".</param>
	public sealed record Timeline( string Label, IReadOnlyList<Tick> Ticks, IReadOnlyList<Bar> Bars, IReadOnlyList<Tag> Tags, string? Today, string TodayText );

	/// <param name="Span">"Aug 31, 2026 - May 29, 2027"; null with no sessions.</param>
	/// <param name="Timeline">Null with no sessions.</param>
	/// <param name="HasNotes">Whether any session has notes, which adds the table's Note column.</param>
	/// <param name="SeasonLine">Only with no sessions: "Weekly while the Outdoor Site is open, May 16 - Sep 15".</param>
	public sealed record View( string? Span, Timeline? Timeline, IReadOnlyList<Row> Rows, bool HasNotes, string? SeasonLine );

	/// <param name="season">The site's season covering today, else its next; null with neither.</param>
	public static View For( Site site, ProgramSchedule schedule, SiteSeason? season, IReadOnlyDictionary<string, string?> values, string pathBase, DateOnly today )
	{
		var sessions = schedule.Sessions.Where( s => s.Ranges.Count > 0 ).ToList();

		if ( sessions.Count == 0 )
		{
			var line = season is null
				? $"Weekly while the {site.Name} is open"
				: $"Weekly while the {site.Name} is open, {Short( season.FirstDate )} - {Short( season.LastDate )}";

			return new View( null, null, [], false, line );
		}

		var first = sessions.Min( s => s.Ranges.Min( r => r.First ) );
		var last = sessions.Max( s => s.Ranges.Max( r => r.Last ) );
		var days = (double)( last.DayNumber - first.DayNumber + 1 );

		string At( DateOnly date, double extra = 0 ) => Percent( ( date.DayNumber - first.DayNumber + extra ) * 100 / days );

		var ticks = new List<Tick>();
		for ( var month = new DateOnly( first.Year, first.Month, 1 ).AddMonths( first.Day > 1 ? 1 : 0 ); month <= last; month = month.AddMonths( 1 ) )
		{
			ticks.Add( new Tick( At( month ), month.ToString( "MMM", CultureInfo.InvariantCulture ) ) );
		}

		var bars = new List<Bar>();
		var tags = new List<Tag>();
		var rows = new List<Row>();
		var shorten = sessions.Count > 4;

		foreach ( var session in sessions )
		{
			var start = session.Ranges.Min( r => r.First );
			var end = session.Ranges.Max( r => r.Last );
			var isNow = today >= start && today <= end;
			var dates = session.Ranges.OrderBy( r => r.First ).Select( Range ).ToList();
			var title = $"{session.Name}: {string.Join( "\n", dates )}";

			foreach ( var range in session.Ranges.SelectMany( r => WithoutSkips( r, session.Skips ) ) )
			{
				var width = Percent( ( range.Last.DayNumber - range.First.DayNumber + 1 ) * 100 / days );
				bars.Add( new Bar( $"left: {At( range.First )}; width: calc({width} - 2px)", isNow, title ) );
			}

			tags.Add( new Tag( At( start ), shorten ? SessionNumber().Replace( session.Name, "S$1" ) : session.Name, isNow ) );

			rows.Add( new Row(
				session.Name,
				isNow,
				dates,
				SkipLabel( session ),
				string.IsNullOrWhiteSpace( session.Notes ) ? "" : StaffText.Render( session.Notes, values, false, pathBase ).Html
			) );
		}

		var span = first.Year == last.Year
			? $"{Short( first )} - {Short( last )}, {last.Year}"
			: $"{Short( first )}, {first.Year} - {Short( last )}, {last.Year}";

		var timeline = new Timeline(
			$"{sessions.Count} {( sessions.Count == 1 ? "session" : "sessions" )}, {span}",
			ticks,
			bars,
			tags,
			today >= first && today <= last ? At( today, .5 ) : null,
			$"Today, {today.ToString( "MMMM d", CultureInfo.InvariantCulture )}"
		);

		return new View( span, timeline, rows, rows.Any( r => r.NotesHtml != "" ), null );
	}

	/// <returns>The parts of <paramref name="range"/> outside every skip of five days or more, so the timeline shows breaks; a one-day skip would be too thin to see.</returns>
	private static IEnumerable<DateRange> WithoutSkips( DateRange range, IEnumerable<DateRange> skips )
	{
		var first = range.First;

		foreach ( var skip in skips.Where( s => s.Last.DayNumber - s.First.DayNumber >= 4 && s.Last >= range.First && s.First <= range.Last ).OrderBy( s => s.First ) )
		{
			if ( skip.First > first ) yield return new DateRange { First = first, Last = skip.First.AddDays( -1 ) };
			first = skip.Last.AddDays( 1 );
		}

		if ( first <= range.Last ) yield return new DateRange { First = first, Last = range.Last };
	}

	/// <returns>"Sep 7", "Nov 23-28", "Dec 21 - Jan 2".</returns>
	internal static string Range( DateRange range ) =>
		range.First == range.Last ? Short( range.First )
		: range.First.Year == range.Last.Year && range.First.Month == range.Last.Month ? $"{Short( range.First )}-{range.Last.Day}"
		: $"{Short( range.First )} - {Short( range.Last )}";

	internal static string? SkipLabel( ProgramSession session ) => session.Skips.Count == 0 ? null
		: $"Skips {string.Join( ", ", session.Skips.OrderBy( r => r.First ).Select( Range ) )}";

	private static string Short( DateOnly date ) => date.ToString( "MMM d", CultureInfo.InvariantCulture );

	private static string Percent( double value ) => value.ToString( "0.###", CultureInfo.InvariantCulture ) + "%";

	[GeneratedRegex( @"^Session\s+(\d+)$", RegexOptions.IgnoreCase )]
	private static partial Regex SessionNumber();
}
