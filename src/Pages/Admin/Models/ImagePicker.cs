using Microsoft.AspNetCore.Mvc.Rendering;

namespace Rtc.Web.Pages.Admin;

/// <summary>An image field's picker, rendered by <c>_ImagePicker</c> and run by <c>Scripts/admin/image-picker.ts</c>; it lists and uploads through the Media page's handlers.</summary>
/// <param name="Name">The posted field name, e.g. "Input.PhotoId".</param>
/// <param name="Picked">The field's image; null when none is picked.</param>
/// <param name="Filter">The Folder/Event filter the list opens on.</param>
/// <param name="UploadFolder">The folder Upload New files into; null leaves Upload New out.</param>
/// <param name="Half">The picker takes half the row from <c>md</c>.</param>
/// <param name="AddSelected">A photo list's add row: no None row, an Add Selected submit button, and Upload New adds the image at once.</param>
/// <param name="Id">The picker button's id when several pickers on a page post the same name; null derives it from <paramref name="Name"/>.</param>
public sealed record ImagePicker( string Name, MediaLibrary.Image? Picked, string Filter, MediaLibrary.Filter? UploadFolder, MediaLibrary.Filters Filters, bool Half = false, bool AddSelected = false, string? Id = null )
{
	public string ElementId => Id ?? TagBuilder.CreateSanitizedId( Name, "_" );

	/// <summary>Set in <c>HttpContext.Items</c> to the folders by a picker with Upload New, so the layout adds the upload dialog once.</summary>
	public const string UploadModalKey = "ImagePicker.UploadModal";

	public static FileDrop UploadDrop => new(
		"image-upload", "Add an Image", "Drop it here or select it from your computer or phone.",
		MediaUploads.Extensions, MediaUploads.MaxMegabytes, 1, "JPEG, PNG, WebP"
	);

	/// <param name="filter">The filter to open on: a folder's code or <see cref="MediaLibrary.EventFilter"/>; one with no images opens on All Images.</param>
	/// <param name="uploadFolder">The folder code Upload New files into; null leaves Upload New out.</param>
	public static async Task<ImagePicker> LoadAsync( MediaLibrary media, string name, int? value, string filter, string? uploadFolder, bool half = false, bool addSelected = false, string? id = null )
	{
		var filters = await media.FiltersAsync();
		var picked = value is { } imageId ? await media.FindAsync( imageId ) : null;

		return new(
			name, picked, filters.Has( filter ) ? filter : MediaLibrary.AllFilter,
			filters.Folders.FirstOrDefault( f => f.Value == uploadFolder ), filters, half, addSelected, id
		);
	}
}
