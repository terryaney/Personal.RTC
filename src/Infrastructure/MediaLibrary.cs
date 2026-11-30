using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Infrastructure;

/// <summary>The <see cref="MediaFile"/> images staff can pick for a page; their files are served at <c>/media</c>.</summary>
public sealed class MediaLibrary( RtcDbContext db )
{
	/// <param name="Path">Relative to <c>DataPath</c>, e.g. <c>media/indoor/Gallery.HomeImage1.jpg</c>.</param>
	/// <param name="ThumbPath">The 600px copy's path, or <paramref name="Path"/> when there is none.</param>
	/// <param name="Caption">The image's caption; null when it has none.</param>
	/// <param name="Where">Its folder's name, or "{event} · {year}" for an image an occurrence owns.</param>
	/// <param name="Focus">The photo's <see cref="MediaFile.Focus"/>.</param>
	public sealed record Image( int Id, string Path, string ThumbPath, string FileName, string? Caption, string Where, int? Focus = null );

	/// <param name="Value">What the picker's filter posts: <see cref="AllFilter"/>, a folder's code or <see cref="EventFilter"/>.</param>
	public sealed record Filter( string Value, string Name );

	/// <param name="Events">The occurrences that own images, newest first.</param>
	public sealed record Filters( IReadOnlyList<Filter> Folders, IReadOnlyList<Filter> Events )
	{
		public bool Has( string value ) => value == AllFilter || Folders.Concat( Events ).Any( f => f.Value == value );
	}

	/// <param name="HasMore">More images match than the list holds, so staff should search.</param>
	public sealed record PickList( IReadOnlyList<Image> Images, bool HasMore );

	public const string PickRule = "Choose an image from the media library, or remove it.";

	public const string AllFilter = "all";

	/// <summary>How many images the picker lists at once.</summary>
	public const int PickerSize = 100;

	public static string EventFilter( int occurrenceId ) => $"event-{occurrenceId}";

	public async Task<Filters> FiltersAsync()
	{
		var folders = await db.MediaFolders.AsNoTracking().OrderBy( f => f.Sort ).Select( f => new Filter( f.Code, f.Name ) ).ToListAsync();
		var events = await db.EventOccurrences.AsNoTracking()
			.Where( o => !o.IsDeleted && !o.Event.IsDeleted && db.MediaFiles.Any( m => m.EventOccurrenceId == o.Id && !m.IsDeleted ) )
			.OrderByDescending( o => o.FirstDate ).ThenByDescending( o => o.Id )
			.Select( o => new { o.Id, o.Event.Title, o.FirstDate } )
			.ToListAsync();

		return new( folders, [ .. events.Select( e => new Filter( EventFilter( e.Id ), EventName( e.Title, e.FirstDate ) ) ) ] );
	}

	/// <param name="filter"><see cref="AllFilter"/>, a folder's code or <see cref="EventFilter"/>; anything else lists nothing.</param>
	/// <param name="picked">The field's image, left out because the picker shows it first itself.</param>
	/// <returns>Up to <see cref="PickerSize"/> images under the filter, newest upload first, whose file name, caption or event title holds every word of <paramref name="search"/>.</returns>
	public async Task<PickList> PickAsync( string? filter, string? search, int? picked )
	{
		var images = Matching( Library(), search ).Where( m => m.Id != picked );

		if ( filter != AllFilter )
		{
			var occurrenceId = filter?.StartsWith( "event-", StringComparison.Ordinal ) == true && int.TryParse( filter[ 6.. ], out var id ) ? id : (int?)null;
			images = occurrenceId is null
				? images.Where( m => m.Folder != null && m.Folder.Code == filter )
				: images.Where( m => m.EventOccurrenceId == occurrenceId );
		}

		var found = await ToImages( images.Take( PickerSize + 1 ) );

		return new( [ .. found.Take( PickerSize ) ], found.Count > PickerSize );
	}

	/// <returns>The images whose file name, caption or event title holds every word of <paramref name="search"/>, ignoring case; all of them when it's blank.</returns>
	public static IQueryable<MediaFile> Matching( IQueryable<MediaFile> images, string? search )
	{
		foreach ( var word in ( search ?? "" ).Split( ' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries ) )
		{
			var pattern = $"%{word.Replace( @"\", @"\\" ).Replace( "%", @"\%" ).Replace( "_", @"\_" )}%";
			images = images.Where( m =>
				EF.Functions.Like( m.FileName, pattern, @"\" )
				|| EF.Functions.Like( m.Caption, pattern, @"\" )
				|| m.EventOccurrence != null && EF.Functions.Like( m.EventOccurrence.Event.Title, pattern, @"\" )
			);
		}

		return images;
	}

	/// <returns>The image, or null when there's no such image or it's deleted.</returns>
	public async Task<Image?> FindAsync( int id ) => ( await ToImages( Library().Where( m => m.Id == id ) ) ).SingleOrDefault();

	public async Task<bool> ExistsAsync( int id ) => await Library().AnyAsync( m => m.Id == id );

	/// <returns>"Rochester City Tennis Championships · 2026", an occurrence's name in the picker.</returns>
	private static string EventName( string title, DateOnly? firstDate ) => firstDate is { } first ? $"{title} · {first.Year}" : title;

	/// <returns>Every image not deleted, newest upload first.</returns>
	private IQueryable<MediaFile> Library() =>
		db.MediaFiles.AsNoTracking().Where( m => !m.IsDeleted ).OrderByDescending( m => m.UploadedAt ).ThenByDescending( m => m.Id );

	private static async Task<List<Image>> ToImages( IQueryable<MediaFile> files )
	{
		var rows = await files
			.Select( m => new
			{
				m.Id, m.FilePath, m.ThumbPath, m.FileName, m.Caption, m.Focus,
				Folder = m.Folder == null ? null : m.Folder.Name,
				Event = m.EventOccurrence == null ? null : m.EventOccurrence.Event.Title,
				FirstDate = m.EventOccurrence == null ? null : m.EventOccurrence.FirstDate
			} )
			.ToListAsync();

		return [ .. rows.Select( m => new Image( m.Id, m.FilePath, m.ThumbPath ?? m.FilePath, m.FileName, m.Caption, m.Folder ?? EventName( m.Event ?? "", m.FirstDate ), m.Focus ) ) ];
	}
}
