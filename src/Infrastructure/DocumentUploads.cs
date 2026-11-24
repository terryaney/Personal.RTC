using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Rtc.Web.Pages.Admin.History;

namespace Rtc.Web.Infrastructure;

/// <summary>Saves uploaded PDFs as <see cref="Document"/> rows and replaces a document's file; its files are served at <c>/documents/{FileName}</c>.</summary>
public sealed partial class DocumentUploads( RtcDbContext db, IOptions<RtcOptions> options, BrochureDrafts drafts )
{
	public const int MaxMegabytes = 15;
	public const int TitleLength = 150;
	public const int FileNameLength = 100;
	public const string TitleRule = "Enter 1 to 150 characters.";
	public const string FileNameRule = "Use up to 100 letters, numbers, dashes and underscores, ending in .pdf (like Indoor_Brochure.pdf), not used by another document, even a deleted one.";
	public static readonly IReadOnlyList<string> Extensions = [ "pdf" ];

	private const long MaxBytes = MaxMegabytes * 1024L * 1024L;
	private const string Folder = "media/documents";

	/// <param name="Bytes">The file's content; null when <paramref name="Problem"/> says why it was refused.</param>
	public sealed record Upload( byte[]? Bytes, string? Problem );

	/// <returns>The document's public path, e.g. <c>/documents/Indoor_Brochure.pdf</c>, without the app's path base.</returns>
	public static string PublicPath( string fileName ) => $"/documents/{fileName}";

	/// <returns>"292 KB" or "1.2 MB".</returns>
	public static string SizeText( long bytes ) => bytes < 1024 * 1024
		? $"{Math.Max( 1, bytes / 1024 )} KB"
		: ( bytes / 1048576d ).ToString( "0.0 'MB'", CultureInfo.InvariantCulture );

	/// <returns>The name trimmed, with spaces as underscores and <c>.pdf</c> added when it's missing; empty for a blank name.</returns>
	public static string NormalizeFileName( string? name )
	{
		var stem = SpaceRuns().Replace( ( name ?? "" ).Trim(), "_" );

		if ( stem.EndsWith( ".pdf", StringComparison.OrdinalIgnoreCase ) )
		{
			stem = stem[ ..^4 ];
		}

		return stem.Length == 0 ? "" : $"{stem}.pdf";
	}

	/// <returns>True when <paramref name="fileName"/>, normalized, follows <see cref="FileNameRule"/> and no document has it in any case, deleted ones included.</returns>
	public async Task<bool> FileNameFreeAsync( string fileName )
	{
		if ( fileName.Length is 0 or > FileNameLength || !FileNamePattern().IsMatch( fileName ) ) return false;

		var lower = fileName.ToLowerInvariant();

		return !await db.Documents.AnyAsync( d => d.FileName.ToLower() == lower );
	}

	/// <summary>Reads the upload, refusing a file over the size limit or one whose content isn't a PDF.</summary>
	public static async Task<Upload> ReadAsync( IFormFile file )
	{
		var name = Path.GetFileName( file.FileName );

		if ( file.Length > MaxBytes ) return new( null, $"{name} is larger than {MaxMegabytes} MB." );

		using var buffer = new MemoryStream( (int)file.Length );
		await file.CopyToAsync( buffer );
		var bytes = buffer.ToArray();

		return bytes.AsSpan( 0, Math.Min( bytes.Length, 1024 ) ).IndexOf( "%PDF-"u8 ) < 0
			? new( null, $"{name} isn't a PDF." )
			: new( bytes, null );
	}

	/// <summary>Writes the PDF into <c>media/documents/</c>, adds its row with its History card and copies the row into open drafts.</summary>
	/// <param name="fileName">Normalized and checked with <see cref="FileNameFreeAsync"/>.</param>
	public async Task<Document> AddAsync( byte[] bytes, string title, string fileName, string pageTitle, string changedBy, DateTime changedAt )
	{
		var document = new Document { FileName = fileName, Title = title, FilePath = await WriteAsync( bytes, fileName, 1 ), Bytes = bytes.Length };
		db.Documents.Add( document );
		await db.SaveChangesAsync();

		ContentHistoryWriter.AddCreated( db, document, pageTitle, title, changedBy, changedAt );
		await db.SaveChangesAsync();
		await drafts.SyncDocumentsAsync( [ document.Id ] );

		return document;
	}

	/// <summary>Writes the new PDF beside the current one (<c>Indoor_Brochure-2.pdf</c>) and points the row at it, keeping the old file for History's Restore; the caller saves.</summary>
	public async Task ReplaceAsync( Document document, byte[] bytes )
	{
		document.FilePath = await WriteAsync( bytes, document.FileName, 2 );
		document.Bytes = bytes.Length;
	}

	/// <returns>The new file's path relative to <c>DataPath</c>: <paramref name="fileName"/>, or with <c>-2</c>, <c>-3</c>… from <paramref name="first"/> on, when a file or a row already has it.</returns>
	private async Task<string> WriteAsync( byte[] bytes, string fileName, int first )
	{
		var stem = Path.GetFileNameWithoutExtension( fileName );

		for ( var n = first; ; n++ )
		{
			var path = $"{Folder}/{( n == 1 ? fileName : $"{stem}-{n}.pdf" )}";

			if ( File.Exists( Full( path ) ) || await db.Documents.AnyAsync( d => d.FilePath == path ) ) continue;

			Directory.CreateDirectory( Path.GetDirectoryName( Full( path ) )! );
			await File.WriteAllBytesAsync( Full( path ), bytes );

			return path;
		}
	}

	private string Full( string relative ) => Path.Combine( options.Value.DataPath, relative );

	[GeneratedRegex( @"^[A-Za-z0-9_-]+\.pdf$" )]
	private static partial Regex FileNamePattern();

	[GeneratedRegex( @"\s+" )]
	private static partial Regex SpaceRuns();
}
