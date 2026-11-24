using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Admin.History;

namespace Rtc.Web.Pages.Admin.Media;

/// <summary>Add Document: the PDF, its Title and its File Name, the <c>/documents/</c> URL that never changes; Save opens the document's page.</summary>
public sealed class AddDocumentModel( DocumentUploads documents, TimeProvider time ) : PageModel
{
	public const string Heading = "Add Document";

	public const string FileRule = "Add a PDF of up to 15 MB.";

	[EditsTable( nameof( Document ) )]
	public sealed class AddInput
	{
		[Display( Name = "PDF" )]
		public IFormFile? File { get; set; }

		[Required, StringLength( DocumentUploads.TitleLength ), Rule( DocumentUploads.TitleRule )]
		public string Title { get; set; } = "";

		[Rule( DocumentUploads.FileNameRule ), Display( Name = "File Name" )]
		public string? FileName { get; set; }
	}

	[BindProperty]
	public AddInput Input { get; set; } = new();

	public FileDrop Drop => new(
		"document", "Add the PDF", "Drop the file here or select it from your computer.",
		DocumentUploads.Extensions, DocumentUploads.MaxMegabytes, 1, "PDF"
	);

	public string ListUrl => Url.Page( "/Admin/Media/Index", new { site = AdminSite.Club, show = IndexModel.DocumentsShow } )!;

	public void OnGet()
	{
	}

	public async Task<IActionResult> OnPostAsync()
	{
		var fileName = DocumentUploads.NormalizeFileName( Input.FileName );

		if ( !await documents.FileNameFreeAsync( fileName ) )
		{
			AddError( nameof( Input.FileName ), DocumentUploads.FileNameRule );
		}

		var upload = Input.File is { } file ? await DocumentUploads.ReadAsync( file ) : null;

		if ( upload is null )
		{
			AddError( nameof( Input.File ), FileRule );
		}
		else if ( upload.Bytes is null )
		{
			AddError( nameof( Input.File ), upload.Problem! );
		}
		else if ( !ModelState.IsValid )
		{
			AddError( nameof( Input.File ), DocumentModel.FileAgain );
		}

		if ( !ModelState.IsValid ) return Page();

		var document = await documents.AddAsync( upload!.Bytes!, Input.Title.Trim(), fileName, IndexModel.Title, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ) );

		TempData[ "Message" ] = $"Added {document.Title} at {DocumentUploads.PublicPath( document.FileName )}.";

		return RedirectToPage( "/Admin/Media/Document", new { site = AdminSite.Club, id = document.Id } );
	}

	private void AddError( string property, string message ) =>
		ModelState.AddModelError( $"{nameof( Input )}.{property}", message );
}
