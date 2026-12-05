using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Rtc.Web.Pages.Admin.Programs;

/// <summary>Program texts: the Take Note list rule, and the plain descriptions History shows for levels and schedules.</summary>
public static partial class ProgramText
{
	public const string ListRule = "Enter a list, one item per line starting with \"- \", with only the values and formatting shown, or leave it blank.";

	/// <returns>True for blank text or a markdown list, every line starting with "- " (a "\" continuation line indented under it is allowed).</returns>
	public static bool IsList( string? text ) =>
		text is null || text.Split( '\n' ).Where( l => l.Trim().Length > 0 ).All( l => ListLinePattern().IsMatch( l ) || ContinuationPattern().IsMatch( l ) );

	/// <returns>The program's notes followed by a schedule's Take Note list, as the public page shows them.</returns>
	public static string? Join( string? notes, string? takeNote ) =>
		string.Join( "\n", new[] { notes, takeNote }.Where( t => !string.IsNullOrWhiteSpace( t ) ) ) is { Length: > 0 } joined ? joined : null;

	public static IReadOnlyList<string> Describe( IEnumerable<ProgramLevel> levels ) =>
		[ .. levels.Select( l => $"{l.Name}{( l.MediumName is null ? "" : $" (medium: {l.MediumName})" )}{( l.ShortName is null ? "" : $" (short: {l.ShortName})" )}{( l.Description is null ? "" : $"\n{l.Description}" )}" ) ];

	/// <param name="levels">The program's levels, naming each weekly hours cell.</param>
	public static string Describe( ProgramSchedule schedule, IReadOnlyList<ProgramLevel> levels )
	{
		var text = new StringBuilder( schedule.Name );

		if ( schedule.TakeNote is { } takeNote )
		{
			text.Append( "\nTake Note:\n" ).Append( takeNote );
		}

		text.Append( "\nSessions:" );
		if ( schedule.Sessions.Count == 0 )
		{
			text.Append( " none (drop-in)" );
		}
		foreach ( var session in schedule.Sessions )
		{
			text.Append( $"\n  {session.Name}: {string.Join( ", ", session.Ranges.Select( Dates ) )}" );
			if ( session.Skips.Count > 0 )
			{
				text.Append( $"; skips {string.Join( ", ", session.Skips.Select( Dates ) )}" );
			}
			if ( session.Notes is { } notes )
			{
				text.Append( $"; notes: {notes.Replace( "\n", " " )}" );
			}
		}

		text.Append( "\nWeekly Hours:" );
		if ( schedule.Hours.Count == 0 )
		{
			text.Append( " none" );
		}
		foreach ( var row in schedule.Hours )
		{
			var cells = row.Cells.Where( c => c.Times.Count > 0 ).Select( c =>
				$"{levels.FirstOrDefault( l => l.Key == c.LevelKey )?.Name ?? c.LevelKey} {string.Join( ", ", c.Times.Select( Times ) )}" );
			var list = string.Join( "; ", cells );
			text.Append( $"\n  {( row.Days.Count == 0 ? "No days" : HoursRow.NameOf( row.Days ) )}: {( list.Length > 0 ? list : "no times" )}" );
		}

		return text.ToString();
	}

	/// <returns>"Aug 31 - Oct 3, 2026", "Sep 7, 2026", or "Nov 30, 2026 - Jan 2, 2027".</returns>
	public static string Dates( DateRange range ) =>
		range.First == range.Last ? range.First.ToString( "MMM d, yyyy", CultureInfo.InvariantCulture )
		: range.First.Year == range.Last.Year ? $"{range.First.ToString( "MMM d", CultureInfo.InvariantCulture )} - {range.Last.ToString( "MMM d, yyyy", CultureInfo.InvariantCulture )}"
		: $"{range.First.ToString( "MMM d, yyyy", CultureInfo.InvariantCulture )} - {range.Last.ToString( "MMM d, yyyy", CultureInfo.InvariantCulture )}";

	/// <returns>"5:30-6:15 PM" or "11:00 AM-12:30 PM".</returns>
	public static string Times( TimeRange time )
	{
		static string Clock( TimeOnly t ) => t.ToString( "h:mm", CultureInfo.InvariantCulture );
		var samePeriod = ( time.Start.Hour < 12 ) == ( time.End.Hour < 12 );
		return $"{Clock( time.Start )}{( samePeriod ? "" : time.Start.ToString( " tt", CultureInfo.InvariantCulture ) )}-{Clock( time.End )}{time.End.ToString( " tt", CultureInfo.InvariantCulture )}";
	}

	[GeneratedRegex( @"^\s*- \S" )]
	private static partial Regex ListLinePattern();

	[GeneratedRegex( @"^ {2,}\S" )]
	private static partial Regex ContinuationPattern();
}
