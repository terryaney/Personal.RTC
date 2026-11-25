using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Media;

namespace Rtc.Web.Pages.Admin;

/// <summary>A document field's picker with its Update and Upload New buttons, rendered by <c>_DocumentPicker</c> and run by <c>Scripts/admin/documents.ts</c>; it uploads through the Media page's handlers.</summary>
/// <param name="Name">The posted field name, e.g. "Input.BrochureDocumentId".</param>
/// <param name="Picked">The field's document; null when none is picked.</param>
/// <param name="UpdateLabel">The update button's text, e.g. "Update Form".</param>
public sealed record DocumentPicker( string Name, int? Picked, IReadOnlyList<DocumentPicker.Option> Options, string UpdateLabel )
{
	/// <param name="OtherUses">Where else the document is used, for the update dialog's warning.</param>
	public sealed record Option( int Id, string Title, string FileName, IReadOnlyList<string> OtherUses );

	/// <summary>Set in <c>HttpContext.Items</c> by a document picker, so the layout adds the upload dialog once.</summary>
	public const string UploadModalKey = "DocumentPicker.UploadModal";

	public string ElementId => TagBuilder.CreateSanitizedId( Name, "_" );

	public bool Has( int id ) => Options.Any( o => o.Id == id );

	public static FileDrop UploadDrop => new(
		"document-upload", "Add the PDF", "Drop the file here or select it from your computer.",
		DocumentUploads.Extensions, DocumentUploads.MaxMegabytes, 1, "PDF"
	);

	/// <summary>Lists the documents that aren't deleted, by title.</summary>
	/// <param name="self">The field's own use (<see cref="DocumentUses.SiteKey"/>, <see cref="DocumentUses.OccurrenceKey"/>), left out of each document's other uses; null when adding.</param>
	public static async Task<DocumentPicker> LoadAsync( RtcDbContext db, IUrlHelper url, string name, int? picked, string updateLabel, string? self )
	{
		var uses = await DocumentUses.ForAsync( db, url );
		var documents = await db.Documents.AsNoTracking().Where( d => !d.IsDeleted ).ToListAsync();

		return new(
			name, picked,
			[
				.. documents
					.OrderBy( d => d.Title, StringComparer.CurrentCultureIgnoreCase )
					.Select( d => new Option( d.Id, d.Title, d.FileName, [ .. uses[ d.Id ].Where( u => u.Key != self ).Select( u => u.Text ) ] ) )
			],
			updateLabel
		);
	}
}
