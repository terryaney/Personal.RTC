using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Rtc.Web.Infrastructure;

/// <summary>The images in <c>{DataPath}/media/{yyyy}/</c> that staff can pick for a page; served at <c>/media</c>.</summary>
public sealed class MediaLibrary( IOptions<RtcOptions> options, RtcDbContext db )
{
	/// <param name="Path">Relative to <c>DataPath</c>, as rows store it, e.g. <c>media/2021/Gallery.HomeImage1.jpg</c>.</param>
	/// <param name="ThumbPath">The 600px copy's path, or <paramref name="Path"/> when there is none.</param>
	/// <param name="Caption">The photo library's caption; null when it has none.</param>
	public sealed record Image( string Path, string ThumbPath, string FileName, string? Caption );

	public const string PickRule = "Choose an image from the media library, or remove it.";

	/// <summary>How many images a picker lists before searching the server; which ones come first is still to decide.</summary>
	public const int PickerSize = 100;

	/// <param name="Images">The first <see cref="PickerSize"/> images, plus <paramref name="current"/>'s when it isn't among them.</param>
	/// <param name="HasMore">The library holds images the list leaves out, so the picker's search asks the server.</param>
	public sealed record PickerList( IReadOnlyList<Image> Images, bool HasMore );

	/// <param name="current">The field's image path, kept in the list so the picker can show it.</param>
	public async Task<PickerList> PickerAsync( string? current )
	{
		var all = await ImagesAsync();
		var first = all.Take( PickerSize ).ToList();

		if ( current is not null && !first.Any( i => i.Path == current ) && all.FirstOrDefault( i => i.Path == current ) is { } picked )
		{
			first.Insert( 0, picked );
		}

		return new( first, all.Count > first.Count );
	}

	/// <returns>Up to <paramref name="take"/> images whose file name or caption holds every word of <paramref name="search"/>.</returns>
	public async Task<IReadOnlyList<Image>> SearchAsync( string? search, int take = 25 )
	{
		var words = ( search ?? "" ).Split( ' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries );

		return
		[
			.. ( await ImagesAsync() )
				.Where( i => words.All( w => i.FileName.Contains( w, StringComparison.OrdinalIgnoreCase ) || i.Caption?.Contains( w, StringComparison.OrdinalIgnoreCase ) == true ) )
				.Take( take )
		];
	}

	public async Task<bool> ExistsAsync( string path ) => ( await ImagesAsync() ).Any( i => i.Path == path );

	private static readonly string[] extensions = [ ".jpg", ".jpeg", ".png", ".webp" ];

	/// <returns>Every image, newest year first, then by file name.</returns>
	public async Task<IReadOnlyList<Image>> ImagesAsync()
	{
		var media = System.IO.Path.Combine( options.Value.DataPath, "media" );
		if ( !Directory.Exists( media ) ) return [];

		var captions = ( await db.Photos.AsNoTracking()
			.Where( p => p.Caption != null )
			.OrderBy( p => p.Id )
			.Select( p => new { p.FilePath, p.Caption } )
			.ToListAsync() )
			.DistinctBy( p => p.FilePath, StringComparer.OrdinalIgnoreCase )
			.ToDictionary( p => p.FilePath, p => p.Caption!, StringComparer.OrdinalIgnoreCase );

		return
		[
			.. Directory.EnumerateDirectories( media )
				.OrderByDescending( year => year, StringComparer.Ordinal )
				.SelectMany( year => Directory.EnumerateFiles( year )
					.Where( file => extensions.Contains( System.IO.Path.GetExtension( file ), StringComparer.OrdinalIgnoreCase ) )
					.Select( file =>
					{
						var yearName = System.IO.Path.GetFileName( year );
						var name = System.IO.Path.GetFileName( file );
						var path = $"media/{yearName}/{name}";
						var thumb = File.Exists( System.IO.Path.Combine( year, "thumbs", name ) ) ? $"media/{yearName}/thumbs/{name}" : path;

						return new Image( path, thumb, name, captions.GetValueOrDefault( path ) );
					} )
					.OrderBy( image => image.FileName, StringComparer.OrdinalIgnoreCase ) )
		];
	}
}
