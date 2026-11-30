using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Admin.History;
using Rtc.Web.Pages.Shared;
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

		[Rule( CropField.Rule ), Display( Name = "Crop" )]
		public int? Focus { get; set; }

		[Rule( "Pick a JPEG, PNG or WebP image up to 15 MB." ), Display( Name = "Replace Image" )]
		public IFormFile? File { get; set; }
	}

	public const string FileAgain = "Add the image again: a file isn't kept when the form has other issues.";

	public FileDrop Drop => new(
		"replace-image", "Upload a New Picture", "Drop the file here or select it from your computer.",
		MediaUploads.Extensions, MediaUploads.MaxMegabytes, 1, "JPEG, PNG, WebP"
	);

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
	public string ParentName => Parent( Url, Image ).Text;

	public string ParentUrl => Parent( Url, Image ).Url!;

	/// <summary>The image's folder in Media, or its occurrence's gallery; Media's Events view once the occurrence or its event is deleted.</summary>
	/// <param name="image">With its folder, or its occurrence and event, loaded.</param>
	public static Crumb Parent( IUrlHelper url, MediaFile image )
	{
		if ( image.EventOccurrence is { } occurrence )
		{
			var name = $"{occurrence.Event.Title} · {occurrence.FirstDate?.Year}";

			return occurrence.IsDeleted || occurrence.Event.IsDeleted
				? new( name, url.Page( "/Admin/Media/Index", new { site = AdminSite.Club, show = IndexModel.EventsShow } ) )
				: new( name, Events.GalleryModel.UrlFor( url, occurrence.EventId, occurrence.Id ) );
		}

		return new( image.Folder!.Name, url.Page( "/Admin/Media/Index", new { site = AdminSite.Club, show = image.Folder.Code } ) );
	}

	public async Task<IActionResult> OnGetAsync()
	{
		if ( !await LoadAsync() ) return NotFound();

		Input = new ImageInput { Caption = Image.Caption, FolderId = Image.FolderId, TakenOn = Image.TakenOn, Focus = Image.Focus };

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

		if ( !PhotoFocus.IsStep( Input.Focus ) )
		{
			ModelState.AddModelError( $"{nameof( Input )}.{nameof( Input.Focus )}", CropField.Rule );
		}

		if ( Input.File is not null && !ModelState.IsValid )
		{
			ModelState.AddModelError( $"{nameof( Input )}.{nameof( Input.File )}", FileAgain );
		}

		if ( !ModelState.IsValid ) return Page();

		var changedBy = User.FindFirstValue( ClaimTypes.Email )!;
		var takenOnKept = Input.TakenOn == Image.TakenOn;
		var focusKept = Input.Focus == Image.Focus;
		Image.Caption = Text( Input.Caption );
		Image.TakenOn = Input.TakenOn;
		Image.Focus = Input.Focus;

		if ( Input.File is { } file )
		{
			var keptTakenOn = takenOnKept ? null : Input.TakenOn;

			if ( await uploads.ReplaceAsync( Image, file, changedBy ) is { } problem )
			{
				ModelState.AddModelError( $"{nameof( Input )}.{nameof( Input.File )}", problem );
				return Page();
			}

			// A date typed on this save wins over the new picture's own.
			Image.TakenOn = keptTakenOn ?? Image.TakenOn;
			if ( focusKept ) Image.Focus = null;
		}

		var undoMove = folder is not null && folder.Id != Image.FolderId ? await uploads.MoveAsync( Image, folder ) : null;

		if ( !ContentHistoryWriter.AddChanges( db, Image, IndexModel.Title, Image.FileName, changedBy, ClubTime.Now( time ) ) )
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
		TempData[ "Message" ] = ( undoMove is null ? $"Saved {Image.FileName}." : $"Saved {Image.FileName} and moved it to {folder!.Name}." )
			+ ( Input.File is null ? "" : " Every page that uses it shows the new picture." );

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
