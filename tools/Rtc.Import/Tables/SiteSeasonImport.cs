using System.Globalization;
using Rtc.Import.Report;
using Rtc.Import.Source;
using Rtc.Web.Data;

namespace Rtc.Import.Tables;

/// <summary>A season created from one or more HoursOfOperation blocks; <see cref="Lines"/> are the hours of its first block.</summary>
public sealed record ImportedSeason( string SiteName, SiteSeason Season, string Key, string[] Lines );

public static class SiteSeasonImport
{
	private static readonly (string Site, string Name, string[] Keys, int BallMachineCount)[] seasons =
	[
		( "Indoor", "Summer", [ "June - July", "August" ], 1 ),
		( "Indoor", "Sept–May", [ "September - May" ], 2 ),
		( "Outdoor", "Summer", [ "May 10th- September 15th" ], 1 )
	];

	public static IReadOnlyList<ImportedSeason> Import( RtcSettings source, SeededSites sites, RtcDbContext db, ImportReport report )
	{
		var blocks = new[]
		{
			( Name: "Indoor", Site: sites.Indoor, Hours: source.Indoor.HoursOfOperation ),
			( Name: "Outdoor", Site: sites.Outdoor, Hours: source.Outdoor.HoursOfOperation )
		};
		var year = source.CurrentYear;

		var table = report.Table(
			"SiteSeason",
			sourceRows: blocks.Sum( b => b.Hours.Length ),
			"Site", "Name", "Source key", "FirstDate", "LastDate", "BallMachineCount (seeded)" );

		var imported = new List<ImportedSeason>();
		foreach ( var block in blocks )
		{
			foreach ( var unmapped in block.Hours.Where( h => !seasons.Any( s => s.Site == block.Name && s.Keys.Contains( h.Key ) ) ) )
			{
				table.NotParsed( $"{block.Name} HoursOfOperation", unmapped.Key, "No season is mapped to this key; not imported" );
			}

			foreach ( var mapped in seasons.Where( s => s.Site == block.Name ) )
			{
				var where = $"{block.Name} HoursOfOperation";
				var parts = mapped.Keys.Select( k => block.Hours.FirstOrDefault( h => h.Key == k ) ).ToArray();

				if ( parts.Any( p => p is null ) )
				{
					table.NotParsed( where, string.Join( ", ", mapped.Keys ), $"Expected these keys for \"{mapped.Name}\"; season not imported" );
					continue;
				}

				var ranges = parts.Select( p => Parse.MonthRange( p!.Key, year ) ).ToArray();
				if ( ranges.Any( r => r is null ) )
				{
					table.NotParsed( where, string.Join( ", ", mapped.Keys ), "Not \"Month[ Nth][ - Month[ Nth]]\"; season not imported" );
					continue;
				}

				var contiguous = ranges.Zip( ranges.Skip( 1 ) ).All( r => r.First!.Value.Last.AddDays( 1 ) == r.Second!.Value.First );
				var sameHours = parts.All( p => p!.Values.SequenceEqual( parts[ 0 ]!.Values ) );
				if ( !contiguous || !sameHours )
				{
					table.NotParsed( where, string.Join( ", ", mapped.Keys ), $"Can only merge into \"{mapped.Name}\" when the months follow on and the hours are the same; season not imported" );
					continue;
				}

				var season = new SiteSeason
				{
					Site = block.Site,
					Name = mapped.Name,
					FirstDate = ranges[ 0 ]!.Value.First,
					LastDate = ranges[ ^1 ]!.Value.Last,
					BallMachineCount = mapped.BallMachineCount
				};
				db.SiteSeasons.Add( season );
				table.Row( block.Name, season.Name, parts[ 0 ]!.Key, Format( season.FirstDate ), Format( season.LastDate ), season.BallMachineCount );

				foreach ( var merged in parts.Skip( 1 ) )
				{
					table.Moved( $"{where} \"{merged!.Key}\"", string.Join( "; ", merged.Values ), $"Same hours as \"{parts[ 0 ]!.Key}\"; merged into {block.Name} \"{season.Name}\"" );
				}

				imported.Add( new ImportedSeason( block.Name, season, parts[ 0 ]!.Key, parts[ 0 ]!.Values ) );
			}
		}

		return imported;
	}

	private static string Format( DateOnly date ) => date.ToString( "yyyy-MM-dd", CultureInfo.InvariantCulture );
}
