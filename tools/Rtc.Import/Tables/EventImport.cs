using System.Globalization;
using System.Text.RegularExpressions;
using Rtc.Import.Report;
using Rtc.Import.Source;

namespace Rtc.Import.Tables;

public static partial class EventImport
{
	private sealed record Approved( string Title, string Body );

	private static readonly Dictionary<string, Approved> approved = new()
	{
		[ "Rochester City Championships" ] = new(
			"Rochester City Championships",
			"Kicks off Friday night with a parent/child round robin. Events: parent/child doubles, JD Advanced through Big Dogs, and adult singles, doubles and mixed. Players may enter up to two events." ),
		[ "July 4th Family Tennis Extravaganza" ] = new(
			"July 4th Family Tennis Extravaganza",
			"""
			- Juniors: Advanced through Big Dogs
			- Adults: all levels welcome

			Root beer floats after the matches.
			""" ),
		[ "Adult Doubles Touranment" ] = new(
			"Adult Doubles Tournament",
			"Men's, women's and mixed doubles events; players may enter up to two. Every team is guaranteed two matches." ),
		[ "Junior Ice Create Tournament" ] = new(
			"Junior Ice Cream Tournament",
			"A fun tournament for juniors, Advanced through Big Dogs: singles on Saturday, doubles on Sunday. Ice cream for the players both days!" ),
		[ "Annual HS Team Challenge Tournament" ] = new(
			"Annual HS Team Challenge Tournament",
			"Round robin play for high school players, grouped by level, with competitive and social groups. Pizza and snacks after play!" )
	};

	/// <summary>Each old event is an annual tournament, so it becomes a recurring event with one occurrence (RTC-07, 2026-11-21).</summary>
	/// <returns>The imported occurrences by their event's approved title.</returns>
	public static IReadOnlyDictionary<string, EventOccurrence> Import(
		RtcSettings source, SeededSites sites, IReadOnlyDictionary<string, Document> documents, RtcDbContext db, ImportReport report )
	{
		var imported = new Dictionary<string, EventOccurrence>();
		var table = report.Table(
			"Event",
			sourceRows: source.Events.Length,
			"Title", "Slug", "Recurring", "Who", "FirstDate", "LastDate", "Site / location", "Entry form", "EntryDeadline", "CostText", "Body" );

		foreach ( var missing in approved.Keys.Where( k => !source.Events.Any( e => e.Title == k ) ) )
		{
			table.NotParsed( "Events", missing, "Has approved copy but no source event" );
		}

		foreach ( var item in source.Events )
		{
			var where = $"Event \"{item.Title}\"";
			if ( !approved.TryGetValue( item.Title, out var copy ) )
			{
				table.NotParsed( where, item.Title, "No approved copy; not imported" );
				continue;
			}

			var when = Parse.DayRange( item.When, source.CurrentYear );
			if ( when is null )
			{
				table.NotParsed( $"{where} When", item.When ?? "", "Not \"Month D[-D][,] [YYYY]\"; dates left empty" );
			}
			else if ( when.Value.YearGuessed )
			{
				table.Guess( $"{where} When", item.When!, $"FirstDate = {Format( when.Value.First )} (no year in the text; used {source.CurrentYear})" );
			}

			var row = new Event { Title = copy.Title, Slug = Slug( copy.Title ), IsRecurring = true, Who = item.Who };
			var occurrence = new EventOccurrence { Event = row, FirstDate = when?.First, LastDate = when?.Last, Body = copy.Body };
			row.Occurrences.Add( occurrence );

			if ( copy.Title != item.Title )
			{
				table.Moved( $"{where} Title", item.Title, $"Replaced by approved title \"{copy.Title}\"" );
			}

			SetWhere( row, item, sites, where, table );
			SetEntryForm( occurrence, item, documents, where, table );

			var lines = item.Content.SelectMany( c => c.Values ).ToArray();
			foreach ( var line in lines )
			{
				var deadline = DeadlinePattern().Match( line );
				var cost = CostPattern().Match( line );

				if ( deadline.Success )
				{
					occurrence.EntryDeadline = Deadline( deadline.Groups[ "date" ].Value, occurrence.FirstDate, $"{where} Content", line, table );
				}
				else if ( cost.Success )
				{
					occurrence.CostText = cost.Groups[ "cost" ].Value.Trim();
				}
			}

			var bodyLines = lines.Where( l => !DeadlinePattern().IsMatch( l ) && !CostPattern().IsMatch( l ) );
			table.Moved( $"{where} Content", string.Join( "\n", bodyLines ), "Replaced by approved copy (RTC-07, 2026-11-16)" );

			db.Events.Add( row );
			imported.Add( row.Title, occurrence );
			table.Row(
				row.Title, row.Slug, "Yes", row.Who, Format( occurrence.FirstDate ), Format( occurrence.LastDate ), row.Site?.Code ?? row.LocationText,
				occurrence.EntryFormDocument?.FileName, Format( occurrence.EntryDeadline ), occurrence.CostText, occurrence.Body );
		}

		return imported;
	}

	private static void SetWhere( Event row, SourceEvent item, SeededSites sites, string where, TableReport table )
	{
		var value = item.Where?.Trim() ?? "";
		if ( value.Equals( "/Facilities/Outdoor", StringComparison.OrdinalIgnoreCase ) )
		{
			row.Site = sites.Outdoor;
		}
		else if ( value.Equals( "/Facilities/Indoor", StringComparison.OrdinalIgnoreCase ) )
		{
			row.Site = sites.Indoor;
		}
		else if ( value.StartsWith( '/' ) )
		{
			table.NotParsed( $"{where} Where", value, "A link that isn't a site page; location left empty" );
		}
		else if ( value.Length > 0 )
		{
			row.LocationText = Parse.PlainText( value );
		}
	}

	private static void SetEntryForm( EventOccurrence row, SourceEvent item, IReadOnlyDictionary<string, Document> documents, string where, TableReport table )
	{
		if ( string.IsNullOrWhiteSpace( item.EntryForm ) )
		{
			return;
		}

		const string prefix = "/documents/";
		var fileName = item.EntryForm.StartsWith( prefix, StringComparison.OrdinalIgnoreCase ) ? item.EntryForm[ prefix.Length.. ] : null;
		if ( fileName is null || !documents.TryGetValue( fileName, out var document ) )
		{
			table.NotParsed( $"{where} EntryForm", item.EntryForm, "Not an imported /documents file; entry form left empty" );
			return;
		}

		row.EntryFormDocument = document;
	}

	private static DateOnly? Deadline( string text, DateOnly? eventDate, string where, string line, TableReport table )
	{
		var dates = eventDate is null ? null : Parse.Dates( text, eventDate.Value.Year );
		if ( dates is not [ var date ] )
		{
			table.NotParsed( where, line, eventDate is null ? "The event has no date to take the year from; deadline left empty" : "Not one date; deadline left empty" );
			return null;
		}

		return date.YearGuessed && date.Date > eventDate ? date.Date.AddYears( -1 ) : date.Date;
	}

	/// <summary>"July 4th Family Tennis Extravaganza" gives "july-4th-family-tennis-extravaganza", as the admin's URL field fills it.</summary>
	private static string Slug( string title ) =>
		SlugPattern().Replace( title.ToLowerInvariant().Replace( "'", "" ).Replace( "’", "" ), "-" ).Trim( '-' );

	private static string Format( DateOnly? date ) => date?.ToString( "yyyy-MM-dd", CultureInfo.InvariantCulture ) ?? "";

	[GeneratedRegex( @"^\s*Entry deadline\s*:?\s*(?<date>.+?)\s*$", RegexOptions.IgnoreCase )]
	private static partial Regex DeadlinePattern();

	[GeneratedRegex( @"^\s*Cost\s*:\s*(?<cost>.+?)\s*$", RegexOptions.IgnoreCase )]
	private static partial Regex CostPattern();

	[GeneratedRegex( "[^a-z0-9]+" )]
	private static partial Regex SlugPattern();
}
