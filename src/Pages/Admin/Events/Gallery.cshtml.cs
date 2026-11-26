using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Media;
using MediaIndex = Rtc.Web.Pages.Admin.Media.IndexModel;

namespace Rtc.Web.Pages.Admin.Events;

/// <summary>An occurrence's gallery: the images it owns, in the order staff drag them into.</summary>
public sealed class GalleryModel( RtcDbContext db, MediaUploads uploads, BrochureDrafts drafts, TimeProvider time ) : PageModel
{
	public const string PageName = "/Admin/Events/Gallery";

	public const string Title = "Gallery";

	public const string Noun = "Photo";

	[BindProperty( SupportsGet = true )]
	public int EventId { get; set; }

	[BindProperty( SupportsGet = true )]
	public int Id { get; set; }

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

	public EventOccurrence Occurrence { get; private set; } = null!;

	/// <summary>The public page the footer's View Site Page opens; null with none.</summary>
	public string? PublicPageUrl { get; private set; }

	public IReadOnlyList<MediaCard> Cards { get; private set; } = [];

	/// <summary>The gallery's images that match the search, on every page.</summary>
	public int Total { get; private set; }

	public int Pages => Math.Max( 1, (int)Math.Ceiling( Total / (double)MediaIndex.PageSize ) );

	/// <summary>Dragging is off while a search is applied, since a filtered order would be ambiguous.</summary>
	public bool Sortable => Query is null;

	/// <returns>"Rochester City Tennis Championships · 2026", the gallery's name in the batch dialog, Media and the image page.</returns>
	public string Place => Name( Occurrence );

	public FileDrop Drop => new(
		"gallery", "Add Photos to the Gallery", "Drop photos here or select them from your computer or phone.",
		MediaUploads.Extensions, MediaUploads.MaxMegabytes, MediaUploads.MaxFilesPerDrop, "JPEG, PNG, WebP"
	);

	public static string UrlFor( IUrlHelper url, int eventId, int occurrenceId ) =>
		url.Page( PageName, new { site = AdminSite.Club, eventId, id = occurrenceId } )!;

	/// <returns>"{event} · {year}".</returns>
	public static string Name( EventOccurrence occurrence ) =>
		occurrence.FirstDate is { } first ? $"{occurrence.Event.Title} · {first.Year}" : occurrence.Event.Title;

	/// <returns>"2026, Jul 17 – Jul 19", or "2026, Jul 17" for a one-day event; the page's title after the event's name.</returns>
	public static string Heading( EventOccurrence occurrence )
	{
		if ( occurrence.FirstDate is not { } first ) return Title;

		var last = occurrence.LastDate ?? first;

		return last == first ? $"{first.Year}, {first:MMM d}" : $"{first.Year}, {first:MMM d} – {last:MMM d}";
	}

	/// <returns>The occurrence editor's URL: a one-time event edits its occurrence on the event's page.</returns>
	public static string OccurrenceUrl( IUrlHelper url, EventOccurrence occurrence ) =>
		occurrence.Event.IsRecurring
			? url.Page( "/Admin/Events/Occurrence", new { site = AdminSite.Club, eventId = occurrence.EventId, id = occurrence.Id } )!
			: EventUrl( url, occurrence.EventId );

	public static string EventUrl( IUrlHelper url, int eventId ) => url.Page( "/Admin/Events/Item", new { site = AdminSite.Club, id = eventId } )!;

	/// <returns>The gallery's crumbs after Events: the event, the occurrence for a recurring event, then <paramref name="last"/>.</returns>
	public static IReadOnlyList<Crumb> Crumbs( IUrlHelper url, EventOccurrence occurrence, Crumb? last )
	{
		var crumbs = new List<Crumb> { new( occurrence.Event.Title, EventUrl( url, occurrence.EventId ) ) };

		if ( occurrence.Event.IsRecurring )
		{
			crumbs.Add( new( occurrence.FirstDate is { } first ? $"{first.Year}" : OccurrenceModel.EditHeading, OccurrenceUrl( url, occurrence ) ) );
		}

		if ( last is not null )
		{
			crumbs.Add( last );
		}

		return crumbs;
	}

	/// <returns>How many images the occurrence's gallery holds, for its Gallery (N) button.</returns>
	public static Task<int> CountAsync( RtcDbContext db, int occurrenceId ) =>
		db.MediaFiles.CountAsync( m => m.EventOccurrenceId == occurrenceId && !m.IsDeleted );

	public static ActionButton Button( IUrlHelper url, int eventId, int occurrenceId, int count ) =>
		new( $"{Title} ({count})", UrlFor( url, eventId, occurrenceId ), "admin-i-image", Primary: false );

	public async Task<IActionResult> OnGetAsync()
	{
		if ( !await LoadAsync() || PageNumber < 1 ) return NotFound();

		SelectedIds = Batch ? MediaIndex.ParseIds( Selected ) : [];
		var images = MediaIndex.Shown( Images().AsNoTracking(), Query, SelectedIds );

		Total = await images.CountAsync();

		if ( PageNumber > Pages ) return NotFound();

		var page = await images
			.OrderBy( m => m.Sort ).ThenBy( m => m.Id )
			.Skip( ( PageNumber - 1 ) * MediaIndex.PageSize ).Take( MediaIndex.PageSize )
			.ToListAsync();
		var uses = await MediaUses.ForAsync( db, Url, [ .. page.Select( m => m.Id ) ] );
		Cards = [ .. page.Select( m => MediaCard.From( m, [ .. uses[ m.Id ] ], Url, false, DeleteUrl( m.Id ), inGallery: true, Sortable ) ) ];

		return Page();
	}

	/// <summary>Saves one dropped image into the gallery, last in its order; the page's script sends each file on its own.</summary>
	/// <returns>The new image's card, or 400 with the reason it was refused.</returns>
	public async Task<IActionResult> OnPostUploadAsync( IFormFile? file )
	{
		if ( !await LoadAsync() ) return NotFound();
		if ( file is null ) return BadRequest( new { message = "Choose an image to upload." } );

		var result = await uploads.SaveImageAsync( file, Occurrence, User.FindFirstValue( ClaimTypes.Email )! );

		if ( result.Image is not { } image ) return BadRequest( new { message = result.Problem } );

		return Partial( "/Pages/Admin/Media/_MediaCard.cshtml", MediaCard.From( image, [], Url, true, DeleteUrl( image.Id ), inGallery: true, sortable: true ) );
	}

	public async Task<IActionResult> OnPostDeleteAsync( int imageId )
	{
		if ( !await LoadAsync() ) return NotFound();

		var image = await Images().SingleOrDefaultAsync( m => m.Id == imageId );

		if ( image is null ) return NotFound();

		var uses = await MediaUses.ForAsync( db, Url, [ image.Id ] );
		var refusal = await MediaDelete.DeleteAsync( db, drafts, image, uses[ image.Id ], User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ) );

		TempData[ refusal is null ? "Message" : "Error" ] = refusal ?? $"Deleted {image.FileName}. View History can restore it.";

		return Redirect( PageUrl( PageNumber ) );
	}

	/// <summary>Deletes up to <see cref="MediaIndex.MaxBatch"/> of the gallery's images; images a field uses are refused and listed.</summary>
	public async Task<IActionResult> OnPostDeleteBatchAsync( [FromBody] int[] ids )
	{
		if ( !await LoadAsync() ) return NotFound();
		if ( ids.Length is 0 or > MediaIndex.MaxBatch ) return BadRequest();

		var images = await Images().Where( m => ids.Contains( m.Id ) ).OrderBy( m => m.FileName ).ToListAsync();

		return new JsonResult( await MediaDelete.BatchAsync( db, drafts, Url, images, ids.Length, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ) ) );
	}

	/// <summary>Saves the gallery's order after a drag: <paramref name="ids"/> is page <see cref="PageNumber"/>'s images in their new order.</summary>
	public async Task<IActionResult> OnPostSortAsync( [FromBody] int[] ids )
	{
		if ( !await LoadAsync() ) return NotFound();

		var all = await Images().OrderBy( m => m.Sort ).ThenBy( m => m.Id ).ToListAsync();
		var start = ( Math.Max( 1, PageNumber ) - 1 ) * MediaIndex.PageSize;
		var shown = all.Skip( start ).Take( ids.Length ).ToList();
		var order = all.Take( start ).Select( m => m.Id ).Concat( ids ).Concat( all.Skip( start + ids.Length ).Select( m => m.Id ) ).ToList();

		if ( !ids.Order().SequenceEqual( shown.Select( m => m.Id ).Order() ) || !RowOrder.Apply( all, order, m => m.Id, ( m, sort ) => m.Sort = sort ) )
		{
			TempData[ "Error" ] = RowOrder.StaleMessage;
			return new ConflictResult();
		}

		await db.SaveChangesAsync();
		await drafts.SyncMediaFilesAsync( [ .. all.Select( m => m.Id ) ] );

		return new NoContentResult();
	}

	public string PageUrl( int pageNumber ) =>
		Url.Page( PageName, new { site = AdminSite.Club, eventId = EventId, id = Id, q = Query, p = pageNumber > 1 ? pageNumber : (int?)null } )!;

	public string ClearUrl => UrlFor( Url, EventId, Id );

	private string DeleteUrl( int imageId ) =>
		Url.Page( PageName, "Delete", new { site = AdminSite.Club, eventId = EventId, id = Id, imageId, q = Query, p = PageNumber > 1 ? PageNumber : (int?)null } )!;

	/// <summary>The gallery's images that aren't deleted, tracked.</summary>
	private IQueryable<MediaFile> Images() => db.MediaFiles.Where( m => m.EventOccurrenceId == Id && !m.IsDeleted );

	/// <returns>False when the occurrence isn't the route event's, or either is deleted.</returns>
	private async Task<bool> LoadAsync()
	{
		if ( await db.EventOccurrences.AsNoTracking().Include( o => o.Event )
			.SingleOrDefaultAsync( o => o.Id == Id && o.EventId == EventId && !o.IsDeleted && !o.Event.IsDeleted ) is not { } occurrence ) return false;

		Occurrence = occurrence;
		PublicPageUrl = await PublicPage.EventAsync( db, EventId, Id );

		return true;
	}
}
