using System.Text.RegularExpressions;
using Rtc.Import.Report;

namespace Rtc.Import.Tables;

public static partial class MediaImport
{
	private const string ImportedBy = "Import";

	private static readonly (string Code, string Name)[] folders =
	[
		( MediaFolder.IndoorCode, "Indoor" ),
		( MediaFolder.OutdoorCode, "Outdoor" ),
		( MediaFolder.ProsCode, "Pros" ),
		( MediaFolder.ProShopCode, "Pro Shop" ),
		( MediaFolder.FlyersCode, "Flyers" ),
		( MediaFolder.ShoutOutsCode, "Shout-Outs" ),
		( MediaFolder.MiscCode, "Miscellaneous" )
	];

	/// <summary>Old images kept, by the folder each goes in (RTC-03 Media plan, "Import"); the pros' headshots go in Pros.</summary>
	private static readonly Dictionary<string, string> folderOf = new( StringComparer.OrdinalIgnoreCase )
	{
		[ "Facility.Indoor.jpg" ] = MediaFolder.IndoorCode,
		[ "Gallery.HomeImage1.jpg" ] = MediaFolder.IndoorCode,
		[ "Gallery.HomeImage3.jpg" ] = MediaFolder.IndoorCode,
		[ "Gallery.IndoorImage2.jpg" ] = MediaFolder.IndoorCode,
		[ "Facility.Outdoor.png" ] = MediaFolder.OutdoorCode,
		[ "Update.Summer.League.jpg" ] = MediaFolder.OutdoorCode,
		[ "Gallery.ProShopImage1.jpg" ] = MediaFolder.ProShopCode,
		[ "Gallery.ProShopImage2.jpg" ] = MediaFolder.ProShopCode,
		[ "Gallery.ProShopImage3.jpg" ] = MediaFolder.ProShopCode,
		[ "Birthday-Parties.jpg" ] = MediaFolder.ProShopCode
	};

	/// <summary>The seeded photo lists, each in order.</summary>
	private static readonly (PhotoList List, string? SiteCode, string? ServiceCode, string[] Files)[] lists =
	[
		( PhotoList.Home, null, null, [ "Facility.Outdoor.png", "Gallery.HomeImage3.jpg", "Gallery.HomeImage1.jpg", "Facility.Indoor.jpg" ] ),
		( PhotoList.Hero, "indoor", null, [ "Gallery.HomeImage1.jpg" ] ),
		( PhotoList.Hero, "outdoor", null, [ "Facility.Outdoor.png" ] ),
		( PhotoList.SitePage, "indoor", null, [ "Gallery.HomeImage1.jpg", "Gallery.IndoorImage2.jpg", "Gallery.HomeImage3.jpg" ] ),
		( PhotoList.SitePage, "outdoor", null, [ "Facility.Outdoor.png", "Update.Summer.League.jpg" ] ),
		( PhotoList.Shop, "indoor", null, [ "Gallery.ProShopImage1.jpg", "Gallery.ProShopImage2.jpg", "Gallery.ProShopImage3.jpg" ] ),
		( PhotoList.Service, null, PriceGroup.PartiesCode, [ "Gallery.IndoorImage2.jpg", "Gallery.HomeImage1.jpg" ] ),
		( PhotoList.Service, null, PriceGroup.BirthdaysCode, [ "Birthday-Parties.jpg" ] )
	];

	private static readonly Dictionary<string, string> sitePhotos = new( StringComparer.OrdinalIgnoreCase )
	{
		[ "Facility.Indoor.jpg" ] = "indoor",
		[ "Facility.Outdoor.png" ] = "outdoor"
	};

	/// <summary>Old pages whose carousel captions become the images' captions; an image's first slide wins.</summary>
	private static readonly string[] carouselPages = [ "Index.cshtml", "Facilities/Indoor.cshtml", "Facilities/ProShop.cshtml" ];

	private const string Layout = "part of the site layout, not the photo library";
	private const string OldGraphic = "a graphic for an old update or event, not shown on the live site";
	private const string NotKept = "an old carousel photo not kept for the new site (Terry, 2026-11-24)";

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
		[ "Gallery.HomeImage2.jpg" ] = NotKept,
		[ "Gallery.HomeImage4.jpg" ] = NotKept,
		[ "Gallery.HomeImage5.jpg" ] = NotKept,
		[ "Gallery.HomeImage6.jpg" ] = NotKept,
		[ "Gallery.HomeImage7.png" ] = "repeats Facility.Outdoor.png (Terry, 2026-11-24)",
		[ "Gallery.IndoorImage1.jpg" ] = "repeats Gallery.HomeImage1.jpg (Terry, 2026-11-24)"
	};

	/// <returns>The imported images by their file name in the old img folder (a pro's without the <c>Pros/</c> prefix).</returns>
	public static IReadOnlyDictionary<string, MediaFile> Import(
		string imagesPath, string pagesPath, string proPhotosPath, string dataPath, SeededSites sites, SeededPriceGroups groups, IReadOnlyDictionary<string, Pro> prosByPhoto,
		RtcDbContext db, ImportReport report )
	{
		var folderRows = SeedFolders( db, report );

		var files = Directory.GetFiles( imagesPath, "*", SearchOption.AllDirectories )
			.Select( f => Path.GetRelativePath( imagesPath, f ).Replace( '\\', '/' ) )
			.OrderBy( f => f, StringComparer.OrdinalIgnoreCase )
			.ToList();
		var remaining = files.ToHashSet( StringComparer.OrdinalIgnoreCase );
		var captions = Captions( pagesPath );

		var table = report.Table( "MediaFile", sourceRows: files.Count, "Folder", "FileName", "Caption", "FilePath", "ThumbPath", "Stored size", "UploadedAt" );
		var imported = new Dictionary<string, MediaFile>( StringComparer.OrdinalIgnoreCase );

		foreach ( var ( file, folderCode ) in folderOf )
		{
			if ( remaining.Remove( file ) )
			{
				imported.Add( file, AddFile( file, folderRows[ folderCode ], captions.GetValueOrDefault( file ), imagesPath, dataPath, db, table ) );
			}
		}

		foreach ( var file in remaining.Where( f => f.StartsWith( "Pros/", StringComparison.OrdinalIgnoreCase ) ).ToList() )
		{
			remaining.Remove( file );
			var name = file[ "Pros/".Length.. ];

			if ( prosByPhoto.TryGetValue( name, out var pro ) )
			{
				pro.Photo = AddFile( file, folderRows[ MediaFolder.ProsCode ], pro.Name, imagesPath, dataPath, db, table );
				imported.Add( name, pro.Photo );
				table.Moved( $"img/{file}", file, $"Pro.PhotoId on {pro.Slug}; captioned with the pro's name" );
			}
			else
			{
				table.Moved( $"img/{file}", file, "Not imported: not a pro on the old Pros page" );
			}
		}

		var stock = Directory.GetFiles( proPhotosPath )
			.Select( Path.GetFileName )
			.OrderBy( f => f, StringComparer.OrdinalIgnoreCase )
			.ToDictionary( f => f!, f => AddFile( f!, folderRows[ MediaFolder.ProsCode ], "Stock pro photo", proPhotosPath, dataPath, db, table ), StringComparer.OrdinalIgnoreCase );

		foreach ( var pro in db.Pros.Local.Where( p => p.Photo is null ) )
		{
			if ( ProImport.StockPhotos.TryGetValue( pro.Slug, out var file ) )
			{
				if ( stock.TryGetValue( file, out var image ) )
				{
					pro.Photo = image;
					table.Moved( $"ProPhotos/{file}", file, $"Pro.PhotoId on {pro.Slug} (Terry, 2026-11-30)" );
				}
				else
				{
					table.NotParsed( "ProPhotos", file, $"Stock photo for {pro.Slug} is missing; the pro has no photo" );
				}
			}
		}

		foreach ( var ( file, siteCode ) in sitePhotos )
		{
			if ( imported.TryGetValue( file, out var image ) )
			{
				( siteCode == "indoor" ? sites.Indoor : sites.Outdoor ).Photo = image;
				table.Moved( $"img/{file}", file, $"Site.PhotoId on {siteCode}" );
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
			table.NotParsed( $"img/{file}", file, "No folder or reason in the step; not imported" );
		}

		foreach ( var missing in folderOf.Keys.Concat( notImported.Keys ).Where( k => !files.Contains( k, StringComparer.OrdinalIgnoreCase ) ) )
		{
			table.NotParsed( "img", missing, "Named in the step but the file is missing" );
		}

		SeedLists( imported, sites, groups, db, report );

		return imported;
	}

	private static Dictionary<string, MediaFolder> SeedFolders( RtcDbContext db, ImportReport report )
	{
		var table = report.Table( "MediaFolder", sourceRows: null, "Code", "Name", "Sort" );
		var rows = new Dictionary<string, MediaFolder>();
		var sort = 0;

		foreach ( var ( code, name ) in folders )
		{
			var folder = new MediaFolder { Code = code, Name = name, Sort = ++sort };
			db.MediaFolders.Add( folder );
			rows.Add( code, folder );
			table.Row( folder.Code, folder.Name, folder.Sort );
		}

		return rows;
	}

	private static void SeedLists( Dictionary<string, MediaFile> imported, SeededSites sites, SeededPriceGroups groups, RtcDbContext db, ImportReport report )
	{
		var table = report.Table( "Photo", sourceRows: null, "List", "Owner", "Sort", "FileName" );
		PriceGroup[] serviceGroups = [ groups.PrivateLessons, groups.Parties, groups.BirthdayParties ];

		foreach ( var ( list, siteCode, serviceCode, files ) in lists )
		{
			var site = siteCode switch { null => null, "indoor" => sites.Indoor, _ => sites.Outdoor };
			var group = serviceCode is null ? null : serviceGroups.Single( g => g.Code == serviceCode );
			var owner = site?.Name ?? group?.Name ?? "Club";
			var sort = 0;

			foreach ( var file in files )
			{
				if ( !imported.TryGetValue( file, out var image ) )
				{
					table.NotParsed( $"{list} list ({owner})", file, "Image not imported; left off the list" );
					continue;
				}

				db.Photos.Add( new Photo { MediaFile = image, List = list, Site = site, PriceGroup = group, Sort = ++sort, Active = true } );
				table.Row( list, owner, sort, image.FileName );
			}
		}
	}

	internal static MediaFile AddFile( string file, MediaFolder folder, string? caption, string imagesPath, string dataPath, RtcDbContext db, TableReport table )
	{
		var source = Path.Combine( imagesPath, file );
		var name = Path.GetFileNameWithoutExtension( file ).Replace( ' ', '-' ) + Path.GetExtension( file ).ToLowerInvariant();
		var filePath = $"media/{folder.Code}/{name}";
		var thumbPath = $"media/{folder.Code}/thumbs/{name}";

		ResizedImage full;
		using ( var input = File.OpenRead( source ) )
		{
			full = ImageResizer.Save( input, Path.Combine( dataPath, filePath ), ImageResizer.FullSize );
		}

		using ( var input = File.OpenRead( source ) )
		{
			ImageResizer.Save( input, Path.Combine( dataPath, thumbPath ), ImageResizer.ThumbSize );
		}

		var image = new MediaFile
		{
			Folder = folder,
			FileName = name,
			FilePath = filePath,
			ThumbPath = thumbPath,
			Caption = caption,
			TakenOn = ExifDate.Read( File.ReadAllBytes( source ) ),
			Width = full.Width,
			Height = full.Height,
			Bytes = full.Bytes,
			UploadedBy = ImportedBy,
			UploadedAt = File.GetLastWriteTime( source )
		};
		db.MediaFiles.Add( image );
		table.Row( folder.Name, name, caption, filePath, thumbPath, $"{full.Width}×{full.Height}, {full.Bytes / 1024} KB", $"{image.UploadedAt:yyyy-MM-dd}" );

		return image;
	}

	/// <returns>Each carousel image's caption from the first slide showing it.</returns>
	private static Dictionary<string, string> Captions( string pagesPath )
	{
		var captions = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );

		foreach ( var page in carouselPages )
		{
			foreach ( Match slide in SlidePattern().Matches( File.ReadAllText( Path.Combine( pagesPath, page ) ) ) )
			{
				if ( Parse.PlainText( slide.Groups[ "caption" ].Value ) is { Length: > 0 } caption )
				{
					captions.TryAdd( slide.Groups[ "file" ].Value, caption );
				}
			}
		}

		return captions;
	}

	[GeneratedRegex( @"<img src=""~/img/(?<file>[^""]+)""\s*/?>\s*<div class=""carousel-caption"">(?<caption>.*?)</div>", RegexOptions.Singleline )]
	private static partial Regex SlidePattern();
}
