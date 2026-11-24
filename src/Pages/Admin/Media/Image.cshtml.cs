using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Admin.History;
using static Rtc.Web.Pages.Admin.Forms.FormValues;

namespace Rtc.Web.Pages.Admin.Media;

public sealed class ImageModel( RtcDbContext db, MediaUploads uploads, BrochureDrafts drafts, TimeProvider time ) : PageModel
{
	[EditsTable( nameof( MediaFile ) )]
	public sealed class ImageInput
	{
		public const string FolderRule = "Pick a folder.";

		[StringLength( 300 ), Rule( "Use 300 characters or fewer, or leave it blank." )]
		public string? Caption { get; set; }

		[Rule( FolderRule ), Display( Name = "Folder" )]
		public int? FolderId { get; set; }

		[Rule( "Enter a date, or leave it blank." ), Display( Name = "Taken On" )]
		public DateOnly? TakenOn { get; set; }
	}

	[BindProperty( SupportsGet = true )]
	public int Id { get; set; }

	[BindProperty]
	public ImageInput Input { get; set; } = new();

	public MediaFile Image { get; private set; } = null!;

	public IReadOnlyList<MediaFolder> Folders { get; private set; } = [];

	public IReadOnlyList<MediaUses.Use> Uses { get; private set; } = [];

	/// <summary>Why Delete is refused, when an image field uses the image.</summary>
	public string? DeleteRefusal { get; private set; }

	public string DeleteConfirm { get; private set; } = "";

	/// <summary>The folder's or the occurrence's name, the page's parent.</summary>
	public string ParentName => Image.Folder?.Name ?? $"{Image.EventOccurrence!.Event.Title} · {Image.EventOccurrence.FirstDate?.Year}";

	public string ParentUrl => Url.Page( "/Admin/Media/Index", new { site = AdminSite.Club, show = Image.Folder?.Code ?? IndexModel.EventsShow } )!;

	public async Task<IActionResult> OnGetAsync()
	{
		if ( !await LoadAsync() ) return NotFound();

		Input = new ImageInput { Caption = Image.Caption, FolderId = Image.FolderId, TakenOn = Image.TakenOn };

		return Page();
	}

	public async Task<IActionResult> OnPostAsync()
	{
		if ( !await LoadAsync() ) return NotFound();

		var folder = Image.Folder is null ? null : Folders.FirstOrDefault( f => f.Id == Input.FolderId );

		if ( Image.Folder is not null && folder is null )
		{
			ModelState.AddModelError( $"{nameof( Input )}.{nameof( Input.FolderId )}", ImageInput.FolderRule );
		}

		if ( !ModelState.IsValid ) return Page();

		Image.Caption = Text( Input.Caption );
		Image.TakenOn = Input.TakenOn;
		var undoMove = folder is not null && folder.Id != Image.FolderId ? await uploads.MoveAsync( Image, folder ) : null;

		if ( !ContentHistoryWriter.AddChanges( db, Image, IndexModel.Title, Image.FileName, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ) ) )
		{
			TempData[ "Message" ] = ContentHistoryWriter.NothingChanged;
			return Redirect( ParentUrl );
		}

		try
		{
			await db.SaveChangesAsync();
		}
		catch
		{
			undoMove?.Invoke();
			throw;
		}

		await drafts.SyncMediaFilesAsync( [ Image.Id ] );
		TempData[ "Message" ] = undoMove is null ? $"Saved {Image.FileName}." : $"Saved {Image.FileName} and moved it to {folder!.Name}.";

		return Redirect( ParentUrl );
	}

	public async Task<IActionResult> OnPostDeleteAsync()
	{
		if ( !await LoadAsync() ) return NotFound();

		if ( await MediaDelete.DeleteAsync( db, drafts, Image, Uses, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ) ) is { } refusal )
		{
			TempData[ "Error" ] = refusal;
			return RedirectToPage( new { site = AdminSite.Club, id = Id } );
		}

		TempData[ "Message" ] = $"Deleted {Image.FileName}. View History can restore it.";

		return Redirect( ParentUrl );
	}

	/// <returns>False when the image isn't found or is deleted.</returns>
	private async Task<bool> LoadAsync()
	{
		var image = await db.MediaFiles
			.Include( m => m.Folder )
			.Include( m => m.EventOccurrence ).ThenInclude( o => o!.Event )
			.SingleOrDefaultAsync( m => m.Id == Id && !m.IsDeleted );

		if ( image is null ) return false;

		Image = image;
		Folders = await db.MediaFolders.OrderBy( f => f.Sort ).ToListAsync();
		Uses = [ .. ( await MediaUses.ForAsync( db, Url, [ image.Id ] ) )[ image.Id ] ];
		( DeleteRefusal, DeleteConfirm ) = MediaUses.DeleteText( image.FileName, Uses );

		return true;
	}
}
