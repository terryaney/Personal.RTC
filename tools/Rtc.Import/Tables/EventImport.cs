using System.Globalization;
using System.Text.RegularExpressions;
using Rtc.Import.Report;
using Rtc.Import.Source;

namespace Rtc.Import.Tables;

public static partial class EventImport
{
	internal const string ChristmasPartyTitle = "Christmas Tennis Party";
	internal static readonly DateOnly ChristmasPartyDate = new( 2026, 12, 18 );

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

	private static readonly Dictionary<string, EventTheme> Themes = new()
	{
		[ "Junior Ice Cream Tournament" ] = EventTheme.IceCream,
		[ "July 4th Family Tennis Extravaganza" ] = EventTheme.FourthOfJuly,
		[ "Halloween Tennis Party" ] = EventTheme.Halloween,
		[ "Ladies Night Out" ] = EventTheme.LadiesNightOut,
		[ ChristmasPartyTitle ] = EventTheme.Christmas
	};

	private const string NoBreakSpace = "\u00A0";

	private sealed record Added(
		string Title, string Who, Func<SeededSites, Site> Site, AddedDate[] Dates,
		string Source = "Added from the club's Facebook (Terry, 2026-11-26)" );
	private sealed record AddedDate(
		DateOnly First, DateOnly Last, string Body, string? Cost = null, DateOnly? Deadline = null, string? ClosingSummary = null, TimeOnly? Starts = null, TimeOnly? Ends = null, string? Title = null );

	private static readonly Added[] addedEvents =
	[
		new( "Halloween Tennis Party", "Adults", s => s.Indoor,
		[
			new(
				new( 2025, 11, 1 ), new( 2025, 11, 1 ),
				"Dress your best and stop by for a thriller night of tennis: games, match play and prizes for the best dressed. Levels 2.0 and up, ages 21 and over. BYOB.",
				Cost: "$20 members, $30 public",
				Starts: new( 18, 30 ), Ends: new( 20, 30 ),
				ClosingSummary: $"""
				The Halloween party was a spooktacular success!{NoBreakSpace}👻

				Congrats to Justine & Justine for winning the costume contest, and to Norm & Anita for taking second place!
				""" ),
			new(
				new( 2026, 10, 30 ), new( 2026, 10, 30 ),
				"Two hours of spooky games on the courts, then social time. Come in costume: there's a contest, with prizes! Drill & Play level and up. BYOB, and bring a snack to share. Sign up at the front desk or call us.",
				Deadline: new( 2026, 10, 28 ),
				Starts: new( 19, 0 ), Ends: new( 22, 0 ),
				ClosingSummary: $"""
				Lots of spooky games, great costumes, and plenty of fun on the tennis courts!{NoBreakSpace}👻

				🏆 Costume Contest Winners:

				- 🥇 1st Place: Jessica Balcom
				- 🥈 2nd Place: Shupei Liu
				- 🥉 3rd Place: Ricky Rojas
				""" )
		] ),
		new( "Turkey Tennis", "Adults", s => s.Indoor,
		[
			new(
				new( 2026, 11, 23 ), new( 2026, 11, 23 ),
				"""
				Our 25th annual Turkey Tennis! Two hours of mixed doubles, with singles if the numbers call for it. Two teams battle it out in fierce (but fun) competition, and the winners take home the coveted title of **Turkey Tennis Top Dogs**.

				The best way we know to burn a few extra calories before the feast.
				""",
				Starts: new( 16, 0 ), Ends: new( 18, 0 ) )
		] ),
		new( ChristmasPartyTitle, "Drill & Play and up", s => s.Indoor,
		[
			new(
				ChristmasPartyDate, ChristmasPartyDate,
				"""
				Play tennis games from 7-9 PM, then stay for social time from 9-10 PM. 
				
				## [**Wear your ugliest Christmas sweater for the contest and a chance to win prizes!!**](color:#F11112)
				
				BYOB and bring a snack to share. Sign up at the front desk.
				""",
				Cost: "$20 members, $30 public", Starts: new( 19, 0 ), Ends: new( 22, 0 ), Title: "Christmas Ugly Sweater Tennis Party" )
		], Source: "Added from the club's Christmas party flyer" ),
		new( "Holiday Cup Tennis", "Juniors and Adults", s => s.Indoor,
		[
			new(
				new( 2025, 12, 26 ), new( 2025, 12, 27 ),
				"""
				Work off the cookies! Four draws over the days after Christmas:

				- Tourney & Excellence Group singles: Friday at 9 AM
				- Adult doubles 6.0-7.0: Friday at 6 PM
				- Tourney & Excellence Group doubles: Saturday at 9 AM
				- Adult and Big Dog doubles 8.0-9.0: Saturday at 3 PM

				Spots fill fast, so sign up at the front desk.
				""",
				Cost: "$30 per player for singles, $20 per player for doubles" ),
			new(
				new( 2026, 12, 26 ), new( 2026, 12, 27 ),
				"""
				Work off the cookies! Four draws over the weekend after Christmas:

				- Tourney & Excellence Group singles: Saturday at 9 AM
				- Adult doubles 6.0-7.0: Saturday at 6 PM
				- Tourney & Excellence Group doubles: Sunday at 9 AM
				- Adult and Big Dog doubles 8.0-9.0: Sunday at 3 PM

				Spots fill fast, so sign up at the front desk.
				""",
				Cost: "$30 per player for singles, $20 per player for doubles" )
		] ),
		new( "Ladies Night Out", "Women, 2.5 and up", s => s.Indoor,
		[
			new( new( 2026, 3, 21 ), new( 2026, 3, 21 ), LadiesNightBody, Cost: "$25 members, $30 public", Starts: new( 18, 0 ), Ends: new( 21, 0 ) ),
			new( new( 2027, 3, 20 ), new( 2027, 3, 20 ), LadiesNightBody, Cost: "$25 members, $30 public", Starts: new( 18, 0 ), Ends: new( 21, 0 ) )
		] )
	];

	private const string LadiesNightBody =
		"A night just for the ladies: two hours of games, scrimmages and more, then a social hour (BYOB). It's the easiest way to meet your next doubles partner or teammates. Register at the front desk.";

	/// <summary>Earlier dates of an event from the source, by its approved title; the text is the source date's.</summary>
	private static readonly Dictionary<string, ( DateOnly First, DateOnly Last, string? ClosingSummary )[]> earlierDates = new()
	{
		[ "Junior Ice Cream Tournament" ] =
		[
			( new( 2025, 7, 26 ), new( 2025, 7, 27 ), """
				1. Champions of each draw: Mia Brue, Adrian Bancos, Ryder Niedfeldt
				2. Runners-up of each draw: Mason Lodermeier, Otto Miller, Edward Felmlee
				""" )
		]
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
			"Title", "Slug", "Recurring", "Who", "FirstDate", "LastDate", "StartTime", "EndTime", "Site / location", "Entry form", "EntryDeadline", "CostText", "Body" );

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

			var row = new Event { Title = copy.Title, Slug = Slug( copy.Title ), IsRecurring = true, Who = item.Who, Theme = Themes.GetValueOrDefault( copy.Title ) };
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

			foreach ( var ( first, last, summary ) in earlierDates.GetValueOrDefault( row.Title, [] ) )
			{
				row.Occurrences.Add( new EventOccurrence { Event = row, FirstDate = first, LastDate = last, Body = occurrence.Body, ClosingSummary = summary } );
				table.Moved( where, Format( first ), "Earlier date for its photos (Terry, 2026-11-27)" );
				table.Row( row.Title, row.Slug, "Yes", row.Who, Format( first ), Format( last ), null, null, row.Site?.Code ?? row.LocationText, null, null, null, occurrence.Body );
			}

			db.Events.Add( row );
			imported.Add( row.Title, occurrence );
			table.Row(
				row.Title, row.Slug, "Yes", row.Who, Format( occurrence.FirstDate ), Format( occurrence.LastDate ), null, null, row.Site?.Code ?? row.LocationText,
				occurrence.EntryFormDocument?.FileName, Format( occurrence.EntryDeadline ), occurrence.CostText, occurrence.Body );
		}

		foreach ( var added in addedEvents )
		{
			var row = new Event { Title = added.Title, Slug = Slug( added.Title ), IsRecurring = true, Who = added.Who, Site = added.Site( sites ), Theme = Themes.GetValueOrDefault( added.Title ) };
			foreach ( var date in added.Dates )
			{
				var occurrence = new EventOccurrence
				{
					Event = row, Title = date.Title, FirstDate = date.First, LastDate = date.Last, StartTime = date.Starts, EndTime = date.Ends,
					EntryDeadline = date.Deadline, CostText = date.Cost, Body = date.Body, ClosingSummary = date.ClosingSummary
				};
				row.Occurrences.Add( occurrence );

				table.Moved( $"Event \"{row.Title}\"", Format( date.First ), added.Source );
				table.Row(
					row.Title, row.Slug, "Yes", row.Who, Format( occurrence.FirstDate ), Format( occurrence.LastDate ), Format( occurrence.StartTime ), Format( occurrence.EndTime ),
					row.Site.Code, null, Format( occurrence.EntryDeadline ), occurrence.CostText, occurrence.Body );
			}

			db.Events.Add( row );
			imported.Add( row.Title, row.Occurrences[ ^1 ] );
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

	private static string Format( TimeOnly? time ) => time?.ToString( "HH:mm", CultureInfo.InvariantCulture ) ?? "";

	[GeneratedRegex( @"^\s*Entry deadline\s*:?\s*(?<date>.+?)\s*$", RegexOptions.IgnoreCase )]
	private static partial Regex DeadlinePattern();

	[GeneratedRegex( @"^\s*Cost\s*:\s*(?<cost>.+?)\s*$", RegexOptions.IgnoreCase )]
	private static partial Regex CostPattern();

	[GeneratedRegex( "[^a-z0-9]+" )]
	private static partial Regex SlugPattern();
}
