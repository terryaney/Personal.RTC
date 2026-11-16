using System.Globalization;
using System.Text.RegularExpressions;
using Rtc.Import.Report;
using Rtc.Web.Data;

namespace Rtc.Import.Tables;

public static partial class SeasonHoursImport
{
	public static void Import( IReadOnlyList<ImportedSeason> seasons, RtcDbContext db, ImportReport report )
	{
		var table = report.Table(
			"SeasonHours",
			sourceRows: seasons.Sum( s => s.Lines.Length ),
			"Site", "Season", "Weekday", "Opens", "Closes", "Source line" );

		foreach ( var imported in seasons )
		{
			var where = $"{imported.SiteName} HoursOfOperation \"{imported.Key}\"";
			var hours = new List<(string Line, DayOfWeek Day, TimeOnly Opens, TimeOnly Closes)>();
			var closed = new List<(string Line, DayOfWeek[] Days)>();
			var failed = false;

			foreach ( var line in imported.Lines )
			{
				var open = OpenPattern().Match( line );
				var shut = ClosedPattern().Match( line );
				var range = open.Success ? Parse.TimeRange( open.Groups[ "range" ].Value ) : null;
				var days = Parse.Weekdays( open.Success ? open.Groups[ "days" ].Value : shut.Success ? shut.Groups[ "days" ].Value : null );

				if ( days is null || ( open.Success && ( range is null || range.Value.Start >= range.Value.End ) ) )
				{
					table.NotParsed( where, line, "Not \"h:mmam-h:mmpm, Day[-Day]|Daily\" or \"Closed Day[ & Day]\"; season gets no hours" );
					failed = true;
				}
				else if ( open.Success )
				{
					hours.AddRange( days.Select( d => ( line, d, range!.Value.Start, range.Value.End ) ) );
				}
				else
				{
					closed.Add( ( line, days ) );
				}
			}

			foreach ( var ( line, days ) in closed.Where( c => c.Days.Any( d => hours.Any( h => h.Day == d ) ) ) )
			{
				table.NotParsed( where, line, "A closed day also has open hours; season gets no hours" );
				failed = true;
			}

			if ( failed )
			{
				continue;
			}

			foreach ( var ( line, day, opens, closes ) in hours.OrderBy( h => ( (int)h.Day + 6 ) % 7 ).ThenBy( h => h.Opens ) )
			{
				db.SeasonHours.Add( new SeasonHours { Season = imported.Season, Weekday = day, Opens = opens, Closes = closes } );
				table.Row( imported.SiteName, imported.Season.Name, day, Time( opens ), Time( closes ), line );
			}

			foreach ( var ( line, days ) in closed )
			{
				table.Moved( where, line, $"Closed {string.Join( ", ", days )}: no rows (a day with no rows is closed)" );
			}
		}
	}

	private static string Time( TimeOnly time ) => time.ToString( "HH:mm", CultureInfo.InvariantCulture );

	[GeneratedRegex( @"^\s*(?<range>\d{1,2}(:\d{2})?\s*[ap]m\s*-\s*\d{1,2}(:\d{2})?\s*[ap]m)\s*,\s*(?<days>[^,]+?)\s*$", RegexOptions.IgnoreCase )]
	private static partial Regex OpenPattern();

	[GeneratedRegex( @"^\s*Closed\s+(?<days>.+?)\s*$", RegexOptions.IgnoreCase )]
	private static partial Regex ClosedPattern();
}
