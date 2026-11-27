using Rtc.Import.Report;

namespace Rtc.Import.Tables;

/// <summary>Runs after a save, since a gallery's folder is its occurrence's id.</summary>
public static class EventPhotoImport
{
	private const string ImportedBy = "Import";

	private const bool DoubleForPresentation = true;

	/// <summary>A file name's prefix gives its event; a file in the main folder belongs to <c>Year</c>'s date, one in a year folder to that year's.</summary>
	private static readonly ( string Prefix, string Title, int Year )[] events =
	[
		( "adult-tourney", "Adult Doubles Tournament", 2026 ),
		( "halloween", "Halloween Tennis Party", 2026 ),
		( "high-school", "Annual HS Team Challenge Tournament", 2026 ),
		( "holiday-cup", "Holiday Cup Tennis", 2025 ),
		( "ice-cream", "Junior Ice Cream Tournament", 2026 ),
		( "july-4th", "July 4th Family Tennis Extravaganza", 2026 ),
		( "ladies-night", "Ladies Night Out", 2026 )
	];

	public static void Import( string photosPath, string dataPath, RtcDbContext db, ImportReport report )
	{
		var files = Directory.GetFiles( photosPath, "*", SearchOption.AllDirectories )
			.Select( f => Path.GetRelativePath( photosPath, f ).Replace( '\\', '/' ) )
			.OrderBy( f => f, StringComparer.OrdinalIgnoreCase )
			.ToList();
		var table = report.Table( "MediaFile (event galleries)", sourceRows: files.Count, "Event", "Date", "Sort", "FileName", "FilePath", "Stored size" );
		var occurrences = db.EventOccurrences.Local.ToList();
		var galleries = new Dictionary<EventOccurrence, List<string>>();

		foreach ( var file in files )
		{
			var name = Path.GetFileName( file );
			var match = events.Where( e => name.StartsWith( e.Prefix + "-", StringComparison.OrdinalIgnoreCase ) ).ToArray();
			if ( match is not [ var ( _, title, mainYear ) ] )
			{
				table.NotParsed( $"Event photos/{file}", file, "No event for its name; not imported" );
				continue;
			}

			var folder = Path.GetDirectoryName( file );
			var year = string.IsNullOrEmpty( folder ) ? mainYear : int.TryParse( folder, out var y ) ? y : (int?)null;
			var occurrence = occurrences.SingleOrDefault( o => o.Event.Title == title && o.FirstDate?.Year == year );
			if ( occurrence is null )
			{
				table.NotParsed( $"Event photos/{file}", file, $"{title} has no date in {( year?.ToString() ?? folder )}; not imported" );
				continue;
			}

			if ( !galleries.TryGetValue( occurrence, out var list ) )
			{
				galleries.Add( occurrence, list = [] );
			}

			list.Add( file );
		}

		foreach ( var ( occurrence, list ) in galleries )
		{
			var sort = 0;
			string[] copies = DoubleForPresentation ? [ "", "-2" ] : [ "" ];
			foreach ( var copy in copies )
			{
				foreach ( var file in list )
				{
					var image = AddFile( photosPath, file, copy, occurrence, ++sort, dataPath, db );
					table.Row( occurrence.Event.Title, $"{occurrence.FirstDate:yyyy-MM-dd}", sort, image.FileName, image.FilePath, $"{image.Width}×{image.Height}, {image.Bytes / 1024} KB" );
				}
			}

			if ( DoubleForPresentation )
			{
				table.Moved( $"Event \"{occurrence.Event.Title}\" {occurrence.FirstDate:yyyy-MM-dd}", list.Count == 1 ? "1 photo" : $"{list.Count} photos", "Each added twice for the club presentation (Terry, 2026-11-27)" );
			}
		}
	}

	private static MediaFile AddFile( string photosPath, string file, string copy, EventOccurrence occurrence, int sort, string dataPath, RtcDbContext db )
	{
		var source = Path.Combine( photosPath, file );
		var name = Path.GetFileNameWithoutExtension( file ).Replace( ' ', '-' ) + copy + Path.GetExtension( file ).ToLowerInvariant();
		var directory = MediaUploads.GalleryDirectory( occurrence.Id );
		var filePath = $"media/{directory}/{name}";
		var thumbPath = $"media/{directory}/thumbs/{name}";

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
			EventOccurrence = occurrence,
			FileName = name,
			FilePath = filePath,
			ThumbPath = thumbPath,
			TakenOn = ExifDate.Read( File.ReadAllBytes( source ) ),
			Width = full.Width,
			Height = full.Height,
			Bytes = full.Bytes,
			Sort = sort,
			UploadedBy = ImportedBy,
			UploadedAt = File.GetLastWriteTime( source )
		};
		db.MediaFiles.Add( image );
		return image;
	}
}
