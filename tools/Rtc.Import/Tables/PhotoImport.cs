using System.Globalization;
using System.Text.RegularExpressions;
using Rtc.Import.Report;

namespace Rtc.Import.Tables;

public static partial class PhotoImport
{
	private enum Placement { Home, IndoorSite, Library, Service }

	/// <summary>Old pages whose carousel becomes `Photo` rows, in this order.</summary>
	private static readonly (string Page, Placement Placement, string? Note)[] carousels =
	[
		( "Index.cshtml", Placement.Home, null ),
		( "Facilities/Indoor.cshtml", Placement.IndoorSite, null ),
		( "Facilities/ProShop.cshtml", Placement.Library, "RTC-07 has no Pro Shop placement; in the photo library with no placement" )
	];

	private static readonly Dictionary<string, string> sitePhotos = new( StringComparer.OrdinalIgnoreCase )
	{
		[ "Facility.Indoor.jpg" ] = "indoor",
		[ "Facility.Outdoor.png" ] = "outdoor"
	};

	/// <summary>Images placed on a built-in service group, by the group's code.</summary>
	private static readonly Dictionary<string, string> servicePhotos = new( StringComparer.OrdinalIgnoreCase )
	{
		[ "Birthday-Parties.jpg" ] = PriceGroup.BirthdaysCode
	};

	private const string Layout = "part of the site layout, not the photo library";
	private const string OldGraphic = "a graphic for an old update or event, not shown on the live site";

	private static readonly Dictionary<string, string> notImported = new( StringComparer.OrdinalIgnoreCase )
	{
		[ "Ad.ad_RTCLogoVertical.png" ] = Layout,
		[ "Ad.ad_RTCLogoVerticalOrig.png" ] = Layout,
		[ "logo.png" ] = Layout,
		[ "facebook.png" ] = Layout,
		[ "instagram.png" ] = Layout,
		[ "covid.closed.jpg" ] = "a 2021 COVID notice",
		[ "covid.jpg" ] = "a 2021 COVID notice",
		[ "covid.open.png" ] = "a 2021 COVID notice",
		[ "Adult_Tennis_Camp.png" ] = OldGraphic,
		[ "Ice_Cream_Tourney.png" ] = OldGraphic,
		[ "July_4_Round_Robin.png" ] = OldGraphic,
		[ "pickleball.png" ] = OldGraphic,
		[ "SwingForKutzky.jpg" ] = OldGraphic,
		[ "Update.Summer.League.jpg" ] = OldGraphic
	};

	public static void Import(
		string imagesPath, string pagesPath, string dataPath, SeededSites sites, SeededPriceGroups groups, IReadOnlyDictionary<string, Pro> prosByPhoto,
		RtcDbContext db, ImportReport report )
	{
		var files = Directory.GetFiles( imagesPath, "*", SearchOption.AllDirectories )
			.Select( f => Path.GetRelativePath( imagesPath, f ).Replace( '\\', '/' ) )
			.OrderBy( f => f, StringComparer.OrdinalIgnoreCase )
			.ToList();
		var remaining = files.ToHashSet( StringComparer.OrdinalIgnoreCase );

		var table = report.Table( "Photo", sourceRows: files.Count, "Placement", "Sort", "Source", "Caption", "FilePath", "ThumbPath", "Stored size" );

		var sorts = new Dictionary<Placement, int>();
		foreach ( var ( page, placement, note ) in carousels )
		{
			var where = $"{page} carousel";
			foreach ( Match slide in SlidePattern().Matches( File.ReadAllText( Path.Combine( pagesPath, page ) ) ) )
			{
				var file = slide.Groups[ "file" ].Value;
				if ( !remaining.Remove( file ) )
				{
					table.NotParsed( where, file, "No such image, or it's already placed; slide not imported" );
					continue;
				}

				var photo = new Photo
				{
					Caption = Parse.PlainText( slide.Groups[ "caption" ].Value ),
					ShowOnHome = placement == Placement.Home,
					Site = placement == Placement.IndoorSite ? sites.Indoor : null,
					FilePath = "",
					Active = true
				};
				if ( note is not null )
				{
					table.Moved( where, file, note );
				}
				AddPhoto( photo, file, placement, sorts, imagesPath, dataPath, db, table );
			}
		}

		PriceGroup[] serviceGroups = [ groups.PrivateLessons, groups.Parties, groups.BirthdayParties ];
		foreach ( var ( file, code ) in servicePhotos )
		{
			if ( remaining.Remove( file ) )
			{
				var group = serviceGroups.Single( g => g.Code == code );
				table.Moved( $"img/{file}", file, $"Shown on the old Parties page; placed on the {group.Name} price group (RTC-07, 2026-11-23)" );
				AddPhoto( new Photo { FilePath = "", PriceGroup = group, Active = true }, file, Placement.Service, sorts, imagesPath, dataPath, db, table );
			}
		}

		foreach ( var ( file, siteCode ) in sitePhotos )
		{
			if ( remaining.Remove( file ) )
			{
				var site = siteCode == "indoor" ? sites.Indoor : sites.Outdoor;
				site.PhotoPath = SaveFull( file, imagesPath, dataPath ).FilePath;
				table.Moved( $"img/{file}", file, $"Site.PhotoPath on {siteCode} ({site.PhotoPath})" );
			}
		}

		foreach ( var file in remaining.Where( f => f.StartsWith( "Pros/", StringComparison.OrdinalIgnoreCase ) ).ToList() )
		{
			remaining.Remove( file );
			if ( prosByPhoto.TryGetValue( file[ "Pros/".Length.. ], out var pro ) )
			{
				pro.PhotoPath = SaveFull( file, imagesPath, dataPath ).FilePath;
				table.Moved( $"img/{file}", file, $"Pro.PhotoPath on {pro.Slug} ({pro.PhotoPath})" );
			}
			else
			{
				table.Moved( $"img/{file}", file, "Not imported: not a pro on the old Pros page" );
			}
		}

		foreach ( var file in remaining.Where( f => f.StartsWith( "Advertisements/", StringComparison.OrdinalIgnoreCase ) ).ToList() )
		{
			remaining.Remove( file );
			table.Moved( $"img/{file}", file, "Not imported: ads aren't carried over (RTC-06)" );
		}

		foreach ( var ( file, reason ) in notImported )
		{
			if ( remaining.Remove( file ) )
			{
				table.Moved( $"img/{file}", file, $"Not imported: {reason}" );
			}
		}

		foreach ( var file in remaining )
		{
			table.NotParsed( $"img/{file}", file, "No placement or reason in the step; not imported" );
		}

		var listed = sitePhotos.Keys.Concat( servicePhotos.Keys ).Concat( notImported.Keys );
		foreach ( var missing in listed.Where( k => !files.Contains( k, StringComparer.OrdinalIgnoreCase ) ) )
		{
			table.NotParsed( "img", missing, "Named in the step but the file is missing" );
		}
	}

	private static void AddPhoto( Photo photo, string file, Placement placement, Dictionary<Placement, int> sorts, string imagesPath, string dataPath, RtcDbContext db, TableReport table )
	{
		var full = SaveFull( file, imagesPath, dataPath );
		using ( var input = File.OpenRead( Path.Combine( imagesPath, file ) ) )
		{
			ImageResizer.Save( input, Path.Combine( dataPath, full.ThumbPath ), ImageResizer.ThumbSize );
		}

		photo.FilePath = full.FilePath;
		photo.Sort = sorts[ placement ] = sorts.GetValueOrDefault( placement ) + 1;
		photo.ThumbPath = full.ThumbPath;
		db.Photos.Add( photo );
		table.Row(
			placement switch { Placement.Home => "Home carousel", Placement.IndoorSite => "Indoor site page", Placement.Service => $"{photo.PriceGroup!.Name} price group", _ => "Library" },
			photo.Sort, file, photo.Caption, photo.FilePath, photo.ThumbPath,
			$"{full.Image.Width}×{full.Image.Height}, {full.Image.Bytes / 1024} KB" );
	}

	/// <summary>Saves the full-size copy to media/{yyyy}/ (yyyy from the source file's date); spaces in the name become '-'.</summary>
	private static (string FilePath, string ThumbPath, ResizedImage Image) SaveFull( string file, string imagesPath, string dataPath )
	{
		var source = Path.Combine( imagesPath, file );
		var year = File.GetLastWriteTime( source ).Year.ToString( CultureInfo.InvariantCulture );
		var name = Path.GetFileNameWithoutExtension( file ).Replace( ' ', '-' ) + Path.GetExtension( file ).ToLowerInvariant();
		var filePath = $"media/{year}/{name}";

		using var input = File.OpenRead( source );
		var image = ImageResizer.Save( input, Path.Combine( dataPath, filePath ), ImageResizer.FullSize );
		return ( filePath, $"media/{year}/thumbs/{name}", image );
	}

	[GeneratedRegex( @"<img src=""~/img/(?<file>[^""]+)""\s*/?>\s*<div class=""carousel-caption"">(?<caption>.*?)</div>", RegexOptions.Singleline )]
	private static partial Regex SlidePattern();
}
