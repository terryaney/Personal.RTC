using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;

namespace Rtc.Web.Pages.Admin.Media;

/// <summary>A document's page: its Title, Update File (a new PDF at the same URL) and where it's used.</summary>
public sealed class DocumentModel( RtcDbContext db, DocumentUploads documents, BrochureDrafts drafts ) : PageModel
{
	public const string UpdateFileId = "update-file";

	public const string DocumentsCrumb = "Documents";

	public const string FileAgain = "Add the PDF again: a file isn't kept when the form has other issues.";

	public sealed class DocumentInput
	{
		[Display( Name = "Updated PDF" )]
		public IFormFile? File { get; set; }

		[Required, StringLength( DocumentUploads.TitleLength ), Rule( DocumentUploads.TitleRule )]
		public string Title { get; set; } = "";
	}

	[BindProperty( SupportsGet = true )]
	public int Id { get; set; }

	[BindProperty]
	public DocumentInput Input { get; set; } = new();

	public Document Document { get; private set; } = null!;

	public IReadOnlyList<DocumentUses.Use> Uses { get; private set; } = [];

	/// <summary>Why Delete is refused while something uses the document.</summary>
	public string? DeleteRefusal { get; private set; }

	public FileDrop Drop => new(
		"document", "Upload Updated PDF", "Drop the file here or select it from your computer.",
		DocumentUploads.Extensions, DocumentUploads.MaxMegabytes, 1, "PDF"
	);

	public string ListUrl => Url.Page( "/Admin/Media/Index", new { site = AdminSite.Club, show = IndexModel.DocumentsShow } )!;

	public async Task<IActionResult> OnGetAsync()
	{
		if ( !await LoadAsync() ) return NotFound();

		Input = new DocumentInput { Title = Document.Title };

		return Page();
	}

	public async Task<IActionResult> OnPostAsync()
	{
		if ( !await LoadAsync() ) return NotFound();

		var upload = Input.File is { } file ? await DocumentUploads.ReadAsync( file ) : null;

		if ( upload is { Bytes: null } )
		{
			ModelState.AddModelError( $"{nameof( Input )}.{nameof( Input.File )}", upload.Problem! );
		}
		else if ( upload is not null && !ModelState.IsValid )
		{
			ModelState.AddModelError( $"{nameof( Input )}.{nameof( Input.File )}", FileAgain );
		}

		if ( !ModelState.IsValid ) return Page();

		Document.Title = Input.Title.Trim();

		if ( upload?.Bytes is { } bytes )
		{
			await documents.ReplaceAsync( Document, bytes );
		}

		if ( !SaveChanges.Any( db ) )
		{
			TempData[ "Message" ] = SaveChanges.NothingChanged;
			return Redirect( ListUrl );
		}

		await db.SaveChangesAsync();
		await drafts.SyncDocumentsAsync( [ Document.Id ] );

		TempData[ "Message" ] = upload is null
			? $"Saved {Document.Title}."
			: $"Saved {Document.Title}. {DocumentUploads.PublicPath( Document.FileName )} now serves the new PDF.";

		return Redirect( ListUrl );
	}

	public async Task<IActionResult> OnPostDeleteAsync()
	{
		if ( !await LoadAsync() ) return NotFound();

		if ( DeleteRefusal is not null )
		{
			TempData[ "Error" ] = DeleteRefusal;
			return RedirectToPage( new { site = AdminSite.Club, id = Id } );
		}

		db.Documents.Remove( Document );
		await db.SaveChangesAsync();
		documents.DeleteFile( Document );

		TempData[ "Message" ] = $"Deleted {Document.Title}.";

		return Redirect( ListUrl );
	}

	/// <returns>False when the document isn't found or is deleted.</returns>
	private async Task<bool> LoadAsync()
	{
		if ( await db.Documents.SingleOrDefaultAsync( d => d.Id == Id ) is not { } document ) return false;

		Document = document;
		Uses = [ .. ( await DocumentUses.ForAsync( db, Url, drafts ) )[ document.Id ] ];
		DeleteRefusal = DocumentUses.DeleteRefusal( drafts, document );

		return true;
	}
}
