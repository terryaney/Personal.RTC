using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Infrastructure;

/// <summary>The <see cref="MediaFile"/> images staff can pick for a page; their files are served at <c>/media</c>.</summary>
public sealed class MediaLibrary( RtcDbContext db )
{
	/// <param name="Path">Relative to <c>DataPath</c>, e.g. <c>media/indoor/Gallery.HomeImage1.jpg</c>.</param>
	/// <param name="ThumbPath">The 600px copy's path, or <paramref name="Path"/> when there is none.</param>
	/// <param name="Caption">The image's caption; null when it has none.</param>
	public sealed record Image( int Id, string Path, string ThumbPath, string FileName, string? Caption );

	public const string PickRule = "Choose an image from the media library, or remove it.";

	/// <summary>How many images a picker lists before searching the server.</summary>
	public const int PickerSize = 100;

	/// <param name="Images">The first <see cref="PickerSize"/> images, plus <paramref name="current"/>'s when it isn't among them.</param>
	/// <param name="HasMore">The library holds images the list leaves out, so the picker's search asks the server.</param>
	public sealed record PickerList( IReadOnlyList<Image> Images, bool HasMore );

	/// <param name="current">The field's image id, kept in the list so the picker can show it.</param>
	public async Task<PickerList> PickerAsync( int? current )
	{
		var first = await ToImages( Library().Take( PickerSize + 1 ) );
		var hasMore = first.Count > PickerSize;
		first = first.Take( PickerSize ).ToList();

		if ( current is { } id && first.All( i => i.Id != id ) && await FindAsync( id ) is { } picked )
		{
			first.Insert( 0, picked );
		}

		return new( first, hasMore );
	}

	/// <returns>Up to <paramref name="take"/> images, newest first, whose file name or caption holds every word of <paramref name="search"/>.</returns>
	public async Task<IReadOnlyList<Image>> SearchAsync( string? search, int take = 25 )
	{
		return await ToImages( Matching( Library(), search ).Take( take ) );
	}

	/// <returns>The images whose file name or caption holds every word of <paramref name="search"/>, ignoring case; all of them when it's blank.</returns>
	public static IQueryable<MediaFile> Matching( IQueryable<MediaFile> images, string? search )
	{
		foreach ( var word in ( search ?? "" ).Split( ' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries ) )
		{
			var pattern = $"%{word.Replace( @"\", @"\\" ).Replace( "%", @"\%" ).Replace( "_", @"\_" )}%";
			images = images.Where( m => EF.Functions.Like( m.FileName, pattern, @"\" ) || EF.Functions.Like( m.Caption, pattern, @"\" ) );
		}

		return images;
	}

	/// <returns>The image, or null when there's no such image or it's deleted.</returns>
	public async Task<Image?> FindAsync( int id ) => ( await ToImages( Library().Where( m => m.Id == id ) ) ).SingleOrDefault();

	public async Task<bool> ExistsAsync( int id ) => await Library().AnyAsync( m => m.Id == id );

	/// <returns>Every image not deleted, newest upload first.</returns>
	private IQueryable<MediaFile> Library() =>
		db.MediaFiles.AsNoTracking().Where( m => !m.IsDeleted ).OrderByDescending( m => m.UploadedAt ).ThenByDescending( m => m.Id );

	private static async Task<List<Image>> ToImages( IQueryable<MediaFile> files ) =>
		await files.Select( m => new Image( m.Id, m.FilePath, m.ThumbPath ?? m.FilePath, m.FileName, m.Caption ) ).ToListAsync();
}
