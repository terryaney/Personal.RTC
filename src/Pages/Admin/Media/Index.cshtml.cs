using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.History;

namespace Rtc.Web.Pages.Admin.Media;

public sealed class IndexModel( RtcDbContext db, MediaUploads uploads, DocumentUploads documents, BrochureDrafts drafts, TimeProvider time, MediaLibrary media ) : PageModel
{
	public const string Title = "Media";

	public const string EventsShow = "events";

	public const string DocumentsShow = "documents";

	/// <param name="Uses">How many brochures and entry forms use it.</param>
	/// <param name="DeleteRefusal">Why Delete is refused while something uses it; null when it can be deleted.</param>
	/// <param name="LastChangedAt">The latest save to the document; null when no one has saved it since the import.</param>
	public sealed record DocumentRow( Document Document, int Uses, string? DeleteRefusal, DateTime? LastChangedAt, string? LastChangedBy );

	public const int PageSize = 48;

	public const int MaxBatch = 25;

	/// <summary>The longest caption, as the image page allows.</summary>
	public const int CaptionLength = 300;

	/// <param name="Total">How many images the batch named.</param>
	/// <param name="Issues">Why each image not deleted was refused.</param>
	public sealed record BatchResult( int Deleted, int Total, IReadOnlyList<string> Issues );

	/// <param name="LastUpload">The occurrence's newest image's upload time.</param>
	public sealed record EventRow( int EventId, int OccurrenceId, bool IsRecurring, string Name, DateOnly? FirstDate, DateOnly? LastDate, int Images, DateTime LastUpload );

	/// <summary>A folder's code, <see cref="EventsShow"/> or <see cref="DocumentsShow"/>; blank shows the first folder.</summary>
	[BindProperty( SupportsGet = true, Name = "show" )]
	public string? Show { get; set; }

	[BindProperty( SupportsGet = true, Name = "q" )]
	public string? Query { get; set; }

	[BindProperty( SupportsGet = true, Name = "p" )]
	public int PageNumber { get; set; } = 1;

	/// <summary>Batch delete mode, kept across a search so its selection stays shown.</summary>
	[BindProperty( SupportsGet = true, Name = "batch" )]
	public bool Batch { get; set; }

	/// <summary>The batch's selected image ids, comma separated; a search keeps showing them.</summary>
	[BindProperty( SupportsGet = true, Name = "sel" )]
	public string? Selected { get; set; }

	public IReadOnlyList<int> SelectedIds { get; private set; } = [];

	public IReadOnlyList<MediaFolder> Folders { get; private set; } = [];

	/// <summary>The folder shown; null on the Events and Documents views.</summary>
	public MediaFolder? Folder { get; private set; }

	public IReadOnlyList<MediaCard> Cards { get; private set; } = [];

	/// <summary>The images in the folder that match the search, on every page.</summary>
	public int Total { get; private set; }

	public int Pages => Math.Max( 1, (int)Math.Ceiling( Total / (double)PageSize ) );

	public IReadOnlyList<EventRow> Events { get; private set; } = [];

	public IReadOnlyList<DocumentRow> Documents { get; private set; } = [];

	public FileDrop Drop => new(
		"media", $"Add Images to {Folder!.Name}", $"Drop images here or select them from your computer. They're filed in {Folder.Name}.",
		MediaUploads.Extensions, MediaUploads.MaxMegabytes, MediaUploads.MaxFilesPerDrop, "JPEG, PNG, WebP"
	);

	public async Task<IActionResult> OnGetAsync()
	{
		Folders = await db.MediaFolders.AsNoTracking().OrderBy( f => f.Sort ).ToListAsync();

		if ( Show == EventsShow )
		{
			Events = await EventRowsAsync();
			return Page();
		}

		if ( Show == DocumentsShow )
		{
			Documents = await DocumentRowsAsync();
			return Page();
		}

		Folder = Show is null ? Folders.FirstOrDefault() : Folders.FirstOrDefault( f => f.Code == Show );

		if ( Folder is null || PageNumber < 1 ) return NotFound();

		Show = Folder.Code;
		var inFolder = db.MediaFiles.AsNoTracking().Where( m => m.FolderId == Folder.Id && !m.IsDeleted );
		var images = MediaLibrary.Matching( inFolder, Query );
		SelectedIds = Batch ? ParseIds( Selected ) : [];

		if ( SelectedIds.Count > 0 )
		{
			var matching = images.Select( m => m.Id );
			var selected = SelectedIds;
			images = inFolder.Where( m => matching.Contains( m.Id ) || selected.Contains( m.Id ) );
		}

		Total = await images.CountAsync();

		if ( PageNumber > Pages ) return NotFound();

		var page = await images
			.OrderByDescending( m => m.UploadedAt ).ThenByDescending( m => m.Id )
			.Skip( ( PageNumber - 1 ) * PageSize ).Take( PageSize )
			.ToListAsync();
		var uses = await MediaUses.ForAsync( db, Url, [ .. page.Select( m => m.Id ) ] );
		Cards = [ .. page.Select( m => MediaCard.From( m, [ .. uses[ m.Id ] ], Url, false, Show, Query, PageNumber ) ) ];

		return Page();
	}

	/// <summary>Saves one dropped image into the folder shown; the page's script sends each file on its own.</summary>
	/// <returns>The new image's card, or 400 with the reason it was refused.</returns>
	public async Task<IActionResult> OnPostUploadAsync( IFormFile? file )
	{
		var folder = await db.MediaFolders.SingleOrDefaultAsync( f => f.Code == Show );

		if ( folder is null ) return NotFound();
		if ( file is null ) return BadRequest( new { message = "Choose an image to upload." } );

		var result = await uploads.SaveImageAsync( file, folder, User.FindFirstValue( ClaimTypes.Email )! );

		if ( result.Image is not { } image ) return BadRequest( new { message = result.Problem } );

		return Partial( "_MediaCard", MediaCard.From( image, [], Url, true, folder.Code, null, 1 ) );
	}

	/// <summary>The image picker's list (<c>Shared/_ImagePicker</c>) under its filter and search, every image field's on the site.</summary>
	/// <param name="picked">The field's image, which the picker shows first itself.</param>
	public async Task<IActionResult> OnGetPickAsync( string? filter, int? picked )
	{
		var list = await media.PickAsync( filter, Query, picked );

		return new JsonResult( new { images = list.Images.Select( PickerJson ), more = list.HasMore } );
	}

	/// <summary>The image picker's Upload New: one image and its caption, filed in <paramref name="folder"/>.</summary>
	/// <returns>The new image for the picker, or 400 with the reason it was refused.</returns>
	public async Task<IActionResult> OnPostPickUploadAsync( IFormFile? file, string? folder, string? caption )
	{
		var into = await db.MediaFolders.SingleOrDefaultAsync( f => f.Code == folder );

		if ( into is null ) return NotFound();
		if ( file is null ) return BadRequest( new { message = "Choose an image to upload." } );
		if ( caption?.Trim().Length > CaptionLength ) return BadRequest( new { message = $"Use {CaptionLength} characters or fewer for the caption." } );

		var result = await uploads.SaveImageAsync( file, into, User.FindFirstValue( ClaimTypes.Email )!, caption );

		if ( result.Image is null ) return BadRequest( new { message = result.Problem } );

		return new JsonResult( PickerJson( ( await media.FindAsync( result.Image.Id ) )! ) );
	}

	public async Task<IActionResult> OnPostDeleteAsync( int id )
	{
		var image = await db.MediaFiles.SingleOrDefaultAsync( m => m.Id == id && !m.IsDeleted );

		if ( image is null ) return NotFound();

		var uses = await MediaUses.ForAsync( db, Url, [ image.Id ] );
		var refusal = await MediaDelete.DeleteAsync( db, drafts, image, uses[ image.Id ], User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ) );

		TempData[ refusal is null ? "Message" : "Error" ] = refusal ?? $"Deleted {image.FileName}. View History can restore it.";

		return RedirectToPage( new { site = AdminSite.Club, show = Show, q = Query, p = PageNumber > 1 ? PageNumber : (int?)null } );
	}

	/// <summary>Deletes up to <see cref="MaxBatch"/> images, each as a card's Delete would; images a field uses are refused and listed.</summary>
	public async Task<IActionResult> OnPostDeleteBatchAsync( [FromBody] int[] ids )
	{
		if ( ids.Length is 0 or > MaxBatch ) return BadRequest();

		var images = await db.MediaFiles.Where( m => ids.Contains( m.Id ) && !m.IsDeleted ).OrderBy( m => m.FileName ).ToListAsync();
		var uses = await MediaUses.ForAsync( db, Url, [ .. images.Select( m => m.Id ) ] );
		var changedBy = User.FindFirstValue( ClaimTypes.Email )!;
		var issues = new List<string>();

		foreach ( var image in images )
		{
			if ( await MediaDelete.DeleteAsync( db, drafts, image, uses[ image.Id ], changedBy, ClubTime.Now( time ) ) is { } refusal )
			{
				issues.Add( refusal );
			}
		}

		return new JsonResult( new BatchResult( images.Count - issues.Count, ids.Length, issues ) );
	}

	/// <summary>Soft-deletes a document nothing uses; its URL stops working until History restores it.</summary>
	public async Task<IActionResult> OnPostDeleteDocumentAsync( int id )
	{
		var document = await db.Documents.SingleOrDefaultAsync( d => d.Id == id && !d.IsDeleted );

		if ( document is null ) return NotFound();

		if ( DocumentUses.DeleteRefusal( ( await DocumentUses.ForAsync( db, Url, drafts ) )[ id ] ) is { } refusal )
		{
			TempData[ "Error" ] = refusal;
		}
		else
		{
			document.IsDeleted = true;
			ContentHistoryWriter.AddChanges( db, document, Title, document.Title, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ), HistoryAction.Deleted );
			await db.SaveChangesAsync();
			await drafts.SyncDocumentsAsync( [ document.Id ] );
			TempData[ "Message" ] = $"Deleted {document.Title}. View History can restore it.";
		}

		return Redirect( ShowUrl( DocumentsShow ) );
	}

	/// <summary>A document picker's Upload New: a new document with its own URL.</summary>
	/// <returns>The new document for the picker, or 400 with the reason it was refused.</returns>
	public async Task<IActionResult> OnPostDocumentUploadAsync( IFormFile? file, string? title, string? fileName )
	{
		var name = DocumentUploads.NormalizeFileName( fileName );

		if ( file is null ) return BadRequest( new { message = "Choose a PDF to upload." } );
		if ( string.IsNullOrWhiteSpace( title ) || title.Trim().Length > DocumentUploads.TitleLength ) return BadRequest( new { message = $"Title: {DocumentUploads.TitleRule}" } );
		if ( !await documents.FileNameFreeAsync( name ) ) return BadRequest( new { message = $"File Name: {DocumentUploads.FileNameRule}" } );

		var upload = await DocumentUploads.ReadAsync( file );

		if ( upload.Bytes is null ) return BadRequest( new { message = upload.Problem } );

		var document = await documents.AddAsync( upload.Bytes, title.Trim(), name, Title, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ) );

		return new JsonResult( DocumentJson( document ) );
	}

	/// <summary>A document picker's Update: a new file for the document, keeping its URL.</summary>
	/// <returns>The document, or 400 with the reason the file was refused.</returns>
	public async Task<IActionResult> OnPostDocumentReplaceAsync( int id, IFormFile? file )
	{
		var document = await db.Documents.SingleOrDefaultAsync( d => d.Id == id && !d.IsDeleted );

		if ( document is null ) return NotFound();
		if ( file is null ) return BadRequest( new { message = "Choose a PDF to upload." } );

		var upload = await DocumentUploads.ReadAsync( file );

		if ( upload.Bytes is null ) return BadRequest( new { message = upload.Problem } );

		await documents.ReplaceAsync( document, upload.Bytes );
		ContentHistoryWriter.AddChanges( db, document, Title, document.Title, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ) );
		await db.SaveChangesAsync();
		await drafts.SyncDocumentsAsync( [ document.Id ] );

		return new JsonResult( DocumentJson( document ) );
	}

	private static object DocumentJson( Document document ) => new { id = document.Id, title = document.Title, fileName = document.FileName };

	private object PickerJson( MediaLibrary.Image image ) =>
		new { id = image.Id, fileName = image.FileName, caption = image.Caption, where = image.Where, thumb = Url.Content( $"~/{image.ThumbPath}" ) };

	private static IReadOnlyList<int> ParseIds( string? ids ) =>
		[ .. ( ids ?? "" ).Split( ',', StringSplitOptions.RemoveEmptyEntries ).Select( s => int.TryParse( s, out var id ) ? id : 0 ).Where( id => id > 0 ).Distinct().Take( MaxBatch ) ];

	/// <returns>The URL of the grid's page <paramref name="pageNumber"/> under the current search.</returns>
	public string PageUrl( int pageNumber ) =>
		Url.Page( "/Admin/Media/Index", new { site = AdminSite.Club, show = Show, q = Query, p = pageNumber > 1 ? pageNumber : (int?)null } )!;

	public string ShowUrl( string show ) => Url.Page( "/Admin/Media/Index", new { site = AdminSite.Club, show } )!;

	/// <returns>The documents that aren't deleted, by title.</returns>
	private async Task<IReadOnlyList<DocumentRow>> DocumentRowsAsync()
	{
		var uses = await DocumentUses.ForAsync( db, Url, drafts );
		var rows = await db.Documents.AsNoTracking()
			.Where( d => !d.IsDeleted )
			.Select( d => new
			{
				Document = d,
				Last = db.ContentHistory
					.Where( h => h.TableName == nameof( Document ) && h.RowId == d.Id )
					.OrderByDescending( h => h.ChangedAt )
					.Select( h => new { h.ChangedAt, h.ChangedBy } )
					.FirstOrDefault()
			} )
			.ToListAsync();

		return
		[
			.. rows
				.OrderBy( r => r.Document.Title, StringComparer.CurrentCultureIgnoreCase )
				.Select( r => new DocumentRow( r.Document, uses[ r.Document.Id ].Count(), DocumentUses.DeleteRefusal( uses[ r.Document.Id ] ), r.Last?.ChangedAt, r.Last?.ChangedBy ) )
		];
	}

	/// <returns>The occurrences that own images, newest first.</returns>
	private async Task<IReadOnlyList<EventRow>> EventRowsAsync()
	{
		var galleries = await db.MediaFiles.AsNoTracking()
			.Where( m => m.EventOccurrenceId != null && !m.IsDeleted )
			.GroupBy( m => m.EventOccurrenceId!.Value )
			.Select( g => new { Id = g.Key, Count = g.Count(), Last = g.Max( m => m.UploadedAt ) } )
			.ToListAsync();
		var ids = galleries.Select( g => g.Id ).ToList();
		var occurrences = await db.EventOccurrences.AsNoTracking().Include( o => o.Event )
			.Where( o => ids.Contains( o.Id ) && !o.IsDeleted && !o.Event.IsDeleted )
			.ToListAsync();

		return
		[
			.. occurrences
				.Select( o => ( Occurrence: o, Gallery: galleries.Single( g => g.Id == o.Id ) ) )
				.OrderByDescending( r => r.Occurrence.FirstDate )
				.Select( r => new EventRow(
					r.Occurrence.EventId, r.Occurrence.Id, r.Occurrence.Event.IsRecurring,
					$"{r.Occurrence.Event.Title} · {r.Occurrence.FirstDate?.Year}",
					r.Occurrence.FirstDate, r.Occurrence.LastDate, r.Gallery.Count, r.Gallery.Last
				) )
		];
	}
}
