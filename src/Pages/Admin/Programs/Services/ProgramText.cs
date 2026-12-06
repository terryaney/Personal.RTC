using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Rtc.Web.Pages.Admin.Programs;

/// <summary>Program texts: the Take Note list rule.</summary>
public static partial class ProgramText
{
	public const string ListRule = "Enter a list, one item per line starting with \"- \", with only the values and formatting shown, or leave it blank.";

	/// <returns>True for blank text or a markdown list, every line starting with "- " (a "\" continuation line indented under it is allowed).</returns>
	public static bool IsList( string? text ) =>
		text is null || text.Split( '\n' ).Where( l => l.Trim().Length > 0 ).All( l => ListLinePattern().IsMatch( l ) || ContinuationPattern().IsMatch( l ) );

	/// <returns>The program's notes followed by a schedule's Take Note list, as the public page shows them.</returns>
	public static string? Join( string? notes, string? takeNote ) =>
		string.Join( "\n", new[] { notes, takeNote }.Where( t => !string.IsNullOrWhiteSpace( t ) ) ) is { Length: > 0 } joined ? joined : null;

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
