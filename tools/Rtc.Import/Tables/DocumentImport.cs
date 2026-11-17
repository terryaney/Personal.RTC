using System.Globalization;
using Rtc.Import.Report;
using Rtc.Web.Data;

namespace Rtc.Import.Tables;

public static class DocumentImport
{
	private static readonly Dictionary<string, string> titles = new( StringComparer.OrdinalIgnoreCase )
	{
		[ "2020_Turkey_Tennis.pdf" ] = "Turkey Tennis 2020",
		[ "Adult_Doubles_Tournament.pdf" ] = "Adult Doubles Tournament Entry Form",
		[ "Adult_Tennis_Camp.pdf" ] = "Adult Tennis Camp",
		[ "Family_Day_USTA.pdf" ] = "USTA Family Day",
		[ "Holiday_Tournament.pdf" ] = "Holiday Tournament",
		[ "Ice_Cream_Tournament.pdf" ] = "Ice Cream Tournament",
		[ "Indoor_Brochure.pdf" ] = "Indoor Brochure",
		[ "JobOpportunity_PerforamnceSpecialist.pdf" ] = "Job Opportunity: Performance Specialist",
		[ "July_4_Family_Tournament.pdf" ] = "July 4th Family Tournament",
		[ "Outdoor_Brochure.pdf" ] = "Outdoor Brochure",
		[ "Outdoor_Membership_Agreement.pdf" ] = "Outdoor Membership Agreement",
		[ "Rochester_City_Tennis_Championships.pdf" ] = "Rochester City Tennis Championships Entry Form",
		[ "Spring_Break_Schedule.pdf" ] = "Spring Break Schedule",
		[ "Swing_Kutzky_Registration.pdf" ] = "Swing Kutzky Registration"
	};

	private static readonly Dictionary<string, string> notImported = new( StringComparer.OrdinalIgnoreCase )
	{
		[ "Raise_the_Net_Donor_Form.pdf" ] = "Raise the Net is retired (Terry, 2026-11-16)"
	};

	public static IReadOnlyDictionary<string, Document> Import( string documentsPath, string dataPath, SeededSites sites, RtcDbContext db, ImportReport report )
	{
		var files = Directory.GetFiles( documentsPath ).OrderBy( f => Path.GetFileName( f ), StringComparer.OrdinalIgnoreCase ).ToArray();
		var table = report.Table( "Document", sourceRows: files.Length, "FileName", "Title", "FilePath", "Bytes" );

		var imported = new Dictionary<string, Document>( StringComparer.OrdinalIgnoreCase );
		foreach ( var file in files )
		{
			var fileName = Path.GetFileName( file );
			var where = $"documents/{fileName}";

			if ( notImported.TryGetValue( fileName, out var reason ) )
			{
				table.Moved( where, fileName, $"Not imported: {reason}" );
				continue;
			}

			if ( !titles.TryGetValue( fileName, out var title ) )
			{
				table.NotParsed( where, fileName, "No approved title; not imported" );
				continue;
			}

			var year = File.GetLastWriteTime( file ).Year.ToString( CultureInfo.InvariantCulture );
			var filePath = $"media/{year}/{fileName}";
			var target = Path.Combine( dataPath, "media", year, fileName );
			Directory.CreateDirectory( Path.GetDirectoryName( target )! );
			File.Copy( file, target );

			var document = new Document { FileName = fileName, Title = title, FilePath = filePath };
			db.Documents.Add( document );
			imported.Add( fileName, document );
			table.Row( fileName, title, filePath, new FileInfo( file ).Length );
		}

		foreach ( var missing in titles.Keys.Where( k => !imported.ContainsKey( k ) && !files.Any( f => Path.GetFileName( f ).Equals( k, StringComparison.OrdinalIgnoreCase ) ) ) )
		{
			table.NotParsed( "documents", missing, "Has an approved title but the file is missing" );
		}

		foreach ( var ( siteName, site, fileName ) in new[] { ( "Indoor", sites.Indoor, "Indoor_Brochure.pdf" ), ( "Outdoor", sites.Outdoor, "Outdoor_Brochure.pdf" ) } )
		{
			if ( imported.TryGetValue( fileName, out var brochure ) )
			{
				site.BrochureDocument = brochure;
				table.Moved( $"documents/{fileName}", fileName, $"Site.BrochureDocument on {siteName} (linked from the old {siteName} page)" );
			}
			else
			{
				table.NotParsed( $"{siteName} brochure", fileName, "Brochure not imported; Site.BrochureDocument left empty" );
			}
		}

		return imported;
	}
}
