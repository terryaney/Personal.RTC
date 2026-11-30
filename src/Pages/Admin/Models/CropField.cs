using Microsoft.AspNetCore.Mvc.Rendering;

namespace Rtc.Web.Pages.Admin;

/// <summary>A photo's Crop (<see cref="MediaFile.Focus"/>) with a small preview of it in the site's crop shapes, rendered by <c>_CropField</c> and run by <c>Scripts/admin/crop-field.ts</c>.</summary>
/// <param name="Name">The posted field name, e.g. "Input.Crop".</param>
/// <param name="Value">Null for Default.</param>
/// <param name="Thumb">The photo's 600px copy, app-relative; null hides the field until an image is picked.</param>
/// <param name="Source">The image picker's posted name, or the photo list field's (following its first image); null on the photo's own page.</param>
/// <param name="FromTop">Default crops from the top, as a pro's portrait does, rather than the middle.</param>
public sealed record CropField( string Name, int? Value, string? Thumb, string? Source = null, bool IsList = false, bool FromTop = false, string Label = "Crop" )
{
	public string ElementId => TagBuilder.CreateSanitizedId( Name, "_" );

	public const string Rule = "Pick which part of the photo stays in view, or Default.";

	/// <param name="image">The picked image; null when none is picked.</param>
	public static CropField For( string name, MediaLibrary.Image? image, int? value, string source, bool isList = false, bool fromTop = false, string label = "Crop" ) =>
		new( name, value, image?.ThumbPath is { } thumb ? $"~/{thumb}" : null, source, isList, fromTop, label );
}
