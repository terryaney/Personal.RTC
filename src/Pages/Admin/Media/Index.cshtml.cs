using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Admin.Media;

public sealed class IndexModel( RtcDbContext db, MediaUploads uploads, BrochureDrafts drafts, TimeProvider time ) : PageModel
{
	public const string Title = "Media";

	public const string EventsShow = "events";

	public const int PageSize = 48;

	/// <param name="LastUpload">The occurrence's newest image's upload time.</param>
	public sealed record EventRow( int EventId, int OccurrenceId, bool IsRecurring, string Name, DateOnly? FirstDate, DateOnly? LastDate, int Images, DateTime LastUpload );

	/// <summary>A folder's code, or <see cref="EventsShow"/>; blank shows the first folder.</summary>
	[BindProperty( SupportsGet = true, Name = "show" )]
	public string? Show { get; set; }

	[BindProperty( SupportsGet = true, Name = "q" )]
	public string? Query { get; set; }

	[BindProperty( SupportsGet = true, Name = "p" )]
	public int PageNumber { get; set; } = 1;

	public IReadOnlyList<MediaFolder> Folders { get; private set; } = [];

	/// <summary>The folder shown; null on the Events view.</summary>
	public MediaFolder? Folder { get; private set; }

	public IReadOnlyList<MediaCard> Cards { get; private set; } = [];

	/// <summary>The images in the folder that match the search, on every page.</summary>
	public int Total { get; private set; }

	public int Pages => Math.Max( 1, (int)Math.Ceiling( Total / (double)PageSize ) );

	public IReadOnlyList<EventRow> Events { get; private set; } = [];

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

		Folder = Show is null ? Folders.FirstOrDefault() : Folders.FirstOrDefault( f => f.Code == Show );

		if ( Folder is null || PageNumber < 1 ) return NotFound();

		Show = Folder.Code;
		var images = MediaLibrary.Matching( db.MediaFiles.AsNoTracking().Where( m => m.FolderId == Folder.Id && !m.IsDeleted ), Query );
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

	public async Task<IActionResult> OnPostDeleteAsync( int id )
	{
		var image = await db.MediaFiles.SingleOrDefaultAsync( m => m.Id == id && !m.IsDeleted );

		if ( image is null ) return NotFound();

		var uses = await MediaUses.ForAsync( db, Url, [ image.Id ] );
		var refusal = await MediaDelete.DeleteAsync( db, drafts, image, uses[ image.Id ], User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ) );

		TempData[ refusal is null ? "Message" : "Error" ] = refusal ?? $"Deleted {image.FileName}. View History can restore it.";

		return RedirectToPage( new { site = AdminSite.Club, show = Show, q = Query, p = PageNumber > 1 ? PageNumber : (int?)null } );
	}

	/// <returns>The URL of the grid's page <paramref name="pageNumber"/> under the current search.</returns>
	public string PageUrl( int pageNumber ) =>
		Url.Page( "/Admin/Media/Index", new { site = AdminSite.Club, show = Show, q = Query, p = pageNumber > 1 ? pageNumber : (int?)null } )!;

	public string ShowUrl( string show ) => Url.Page( "/Admin/Media/Index", new { site = AdminSite.Club, show } )!;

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
