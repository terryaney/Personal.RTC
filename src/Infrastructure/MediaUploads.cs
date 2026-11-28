using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Rtc.Web.Infrastructure;

/// <summary>Saves uploaded images into the media library, and moves an image's files between folders; every upload spot uses it.</summary>
public sealed partial class MediaUploads( RtcDbContext db, IOptions<RtcOptions> options, TimeProvider time, BrochureDrafts drafts )
{
	public const int MaxMegabytes = 15;
	public const int MaxFilesPerDrop = 30;
	public static readonly IReadOnlyList<string> Extensions = [ "jpg", "jpeg", "png", "webp" ];

	private const long MaxBytes = MaxMegabytes * 1024L * 1024L;

	/// <param name="Image">The saved image; null when <paramref name="Problem"/> says why it wasn't.</param>
	public sealed record Result( MediaFile? Image, string? Problem );

	/// <summary>Checks the file by its content, resizes it into <paramref name="folder"/> with a 600px thumb, adds its row and copies the row into open drafts.</summary>
	public Task<Result> SaveImageAsync( IFormFile file, MediaFolder folder, string uploadedBy, string? caption = null ) =>
		SaveAsync( file, folder.Code, image => image.FolderId = folder.Id, uploadedBy, caption );

	/// <summary>Saves the image as <see cref="SaveImageAsync(IFormFile, MediaFolder, string, string?)"/> does, into the occurrence's gallery, last in its order.</summary>
	public async Task<Result> SaveImageAsync( IFormFile file, EventOccurrence occurrence, string uploadedBy, string? caption = null )
	{
		var last = await db.MediaFiles.Where( m => m.EventOccurrenceId == occurrence.Id ).MaxAsync( m => (int?)m.Sort ) ?? 0;

		return await SaveAsync( file, GalleryDirectory( occurrence.Id ), image =>
		{
			image.EventOccurrenceId = occurrence.Id;
			image.Sort = last + 1;
		}, uploadedBy, caption );
	}

	/// <returns>The gallery's directory under <c>media/</c>.</returns>
	public static string GalleryDirectory( int occurrenceId ) => $"events/{occurrenceId}";

	/// <param name="directory">The folder's code, or <see cref="GalleryDirectory"/>.</param>
	/// <param name="owner">Sets the row's folder, or its occurrence and place in the gallery.</param>
	private async Task<Result> SaveAsync( IFormFile file, string directory, Action<MediaFile> owner, string uploadedBy, string? caption )
	{
		var written = await WriteAsync( file, directory );
		if ( written.Problem is not null ) return new( null, written.Problem );

		var image = new MediaFile
		{
			FileName = written.FileName,
			FilePath = written.FilePath,
			ThumbPath = written.ThumbPath,
			Caption = string.IsNullOrWhiteSpace( caption ) ? null : caption.Trim(),
			TakenOn = written.TakenOn,
			Width = written.Width,
			Height = written.Height,
			Bytes = written.Bytes,
			UploadedBy = uploadedBy,
			UploadedAt = ClubTime.Now( time )
		};
		owner( image );
		db.MediaFiles.Add( image );
		await db.SaveChangesAsync();
		await drafts.SyncMediaFilesAsync( [ image.Id ] );

		return new( image, null );
	}

	/// <summary>Writes a new picture for the image beside its old files, which stay for History's Restore, and points its row at it; the caller saves.</summary>
	/// <returns>Why the file wasn't taken, and nothing changed; null once the row points at the new files.</returns>
	public async Task<string?> ReplaceAsync( MediaFile image, IFormFile file, string uploadedBy )
	{
		var directory = Path.GetDirectoryName( image.FilePath )!.Replace( '\\', '/' )[ "media/".Length.. ];
		var written = await WriteAsync( file, directory );
		if ( written.Problem is not null ) return written.Problem;

		image.FileName = written.FileName;
		image.FilePath = written.FilePath;
		image.ThumbPath = written.ThumbPath;
		image.TakenOn = written.TakenOn ?? image.TakenOn;
		image.Width = written.Width;
		image.Height = written.Height;
		image.Bytes = written.Bytes;
		image.UploadedBy = uploadedBy;
		image.UploadedAt = ClubTime.Now( time );

		return null;
	}

	/// <param name="Problem">Why nothing was written; the other values are empty then.</param>
	private sealed record Written( string? Problem, string FileName = "", string FilePath = "", string ThumbPath = "", int Width = 0, int Height = 0, long Bytes = 0, DateOnly? TakenOn = null );

	/// <summary>Checks the file by its content and resizes it into <c>media/{directory}</c> under a free name, with a 600px thumb.</summary>
	private async Task<Written> WriteAsync( IFormFile file, string directory )
	{
		var name = Path.GetFileName( file.FileName );

		if ( file.Length > MaxBytes ) return new( $"{name} is larger than {MaxMegabytes} MB." );

		byte[] bytes;
		using ( var buffer = new MemoryStream( (int)file.Length ) )
		{
			await file.CopyToAsync( buffer );
			bytes = buffer.ToArray();
		}

		var extension = Sniff( bytes );

		if ( extension == Heic ) return new( $"{name}: HEIC photos aren't accepted. Save it as a JPEG and try again." );
		if ( extension is null ) return new( $"{name} isn't a JPEG, PNG or WebP image." );

		var original = Path.GetExtension( name ).TrimStart( '.' ).ToLowerInvariant();
		if ( extension == "jpg" && original == "jpeg" )
		{
			extension = original;
		}

		var ( fileName, filePath, thumbPath ) = await FreeNameAsync( directory, $"{Stem( name )}.{extension}" );

		ResizedImage full;
		try
		{
			full = ImageResizer.Save( new MemoryStream( bytes ), Full( filePath ), ImageResizer.FullSize );
			ImageResizer.Save( new MemoryStream( bytes ), Full( thumbPath ), ImageResizer.ThumbSize );
		}
		catch ( InvalidDataException )
		{
			File.Delete( Full( filePath ) );
			File.Delete( Full( thumbPath ) );
			return new( $"{name} couldn't be read as an image." );
		}

		return new( null, fileName, filePath, thumbPath, full.Width, full.Height, full.Bytes, ExifDate.Read( bytes ) );
	}

	/// <returns>True when the image's earlier file is still on disk and no other image has it, so Restore only points the row back (a replaced picture).</returns>
	public async Task<bool> CanPointBackAsync( MediaFile image, string filePath ) =>
		File.Exists( Full( filePath ) ) && !await db.MediaFiles.AnyAsync( m => m.Id != image.Id && m.FilePath == filePath );

	/// <summary>Moves the image's files into <paramref name="folder"/> under a free name and updates its row; the caller saves.</summary>
	/// <returns>An undo that puts the files back, for when the save fails.</returns>
	public async Task<Action> MoveAsync( MediaFile image, MediaFolder folder )
	{
		var ( fileName, filePath, thumbPath ) = await FreeNameAsync( folder.Code, image.FileName );
		var ( oldPath, oldThumb ) = ( image.FilePath, image.ThumbPath );

		Directory.CreateDirectory( Path.GetDirectoryName( Full( filePath ) )! );
		File.Move( Full( oldPath ), Full( filePath ) );

		if ( oldThumb is not null && File.Exists( Full( oldThumb ) ) )
		{
			Directory.CreateDirectory( Path.GetDirectoryName( Full( thumbPath ) )! );
			File.Move( Full( oldThumb ), Full( thumbPath ) );
		}

		image.FolderId = folder.Id;
		image.Folder = folder;
		image.FileName = fileName;
		image.FilePath = filePath;
		image.ThumbPath = oldThumb is null ? null : thumbPath;

		return () =>
		{
			File.Move( Full( filePath ), Full( oldPath ) );
			if ( oldThumb is not null && File.Exists( Full( thumbPath ) ) ) File.Move( Full( thumbPath ), Full( oldThumb ) );
		};
	}

	/// <summary>Moves an image's files back to the paths an earlier save gave it, for History's Restore; the caller updates the row.</summary>
	/// <returns>False, and nothing moved, when another file already has one of those paths.</returns>
	public bool MoveBack( MediaFile image, string filePath, string? thumbPath )
	{
		if ( File.Exists( Full( filePath ) ) || thumbPath is not null && image.ThumbPath is not null && File.Exists( Full( thumbPath ) ) ) return false;

		Directory.CreateDirectory( Path.GetDirectoryName( Full( filePath ) )! );
		File.Move( Full( image.FilePath ), Full( filePath ) );

		if ( thumbPath is not null && image.ThumbPath is not null && File.Exists( Full( image.ThumbPath ) ) )
		{
			Directory.CreateDirectory( Path.GetDirectoryName( Full( thumbPath ) )! );
			File.Move( Full( image.ThumbPath ), Full( thumbPath ) );
		}

		return true;
	}

	private const string Heic = "heic";

	/// <returns>The extension the content is, from its first bytes; <see cref="Heic"/> for an iPhone photo; null for anything else.</returns>
	private static string? Sniff( ReadOnlySpan<byte> bytes )
	{
		if ( bytes.Length >= 3 && bytes[ 0 ] == 0xFF && bytes[ 1 ] == 0xD8 && bytes[ 2 ] == 0xFF ) return "jpg";
		if ( bytes.Length >= 8 && bytes[ ..8 ].SequenceEqual( new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A } ) ) return "png";
		if ( bytes.Length >= 12 && bytes[ ..4 ].SequenceEqual( "RIFF"u8 ) && bytes.Slice( 8, 4 ).SequenceEqual( "WEBP"u8 ) ) return "webp";

		if ( bytes.Length >= 12 && bytes.Slice( 4, 4 ).SequenceEqual( "ftyp"u8 ) )
		{
			var brand = System.Text.Encoding.ASCII.GetString( bytes.Slice( 8, 4 ) );
			if ( brand is "heic" or "heix" or "hevc" or "hevx" or "heim" or "heis" or "mif1" or "msf1" ) return Heic;
		}

		return null;
	}

	/// <returns>The name's stem with spaces as dashes and only letters, numbers, dot, dash and underscore kept.</returns>
	private static string Stem( string name )
	{
		var stem = UnsafeCharacters().Replace( Path.GetFileNameWithoutExtension( name ).Trim().Replace( ' ', '-' ), "" );
		return stem.Length == 0 ? "image" : stem;
	}

	/// <returns><paramref name="name"/> in <c>media/{directory}/</c>, or with <c>-2</c>, <c>-3</c>… when a row (deleted ones too) or a file already has it.</returns>
	private async Task<(string FileName, string FilePath, string ThumbPath)> FreeNameAsync( string directory, string name )
	{
		var stem = Path.GetFileNameWithoutExtension( name );
		var extension = Path.GetExtension( name );

		for ( var n = 1; ; n++ )
		{
			var fileName = n == 1 ? name : $"{stem}-{n}{extension}";
			var filePath = $"media/{directory}/{fileName}";
			var thumbPath = $"media/{directory}/thumbs/{fileName}";

			if ( !File.Exists( Full( filePath ) ) && !File.Exists( Full( thumbPath ) ) && !await db.MediaFiles.AnyAsync( m => m.FilePath == filePath ) )
			{
				return ( fileName, filePath, thumbPath );
			}
		}
	}

	private string Full( string relative ) => Path.Combine( options.Value.DataPath, relative );

	[GeneratedRegex( @"[^A-Za-z0-9._-]" )]
	private static partial Regex UnsafeCharacters();
}
