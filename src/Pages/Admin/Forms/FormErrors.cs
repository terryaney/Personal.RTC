using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Rtc.Web.Pages.Admin.Forms;

public static class FormErrors
{
	/// <summary>One form problem; <paramref name="Label"/> is null for a problem with the whole form.</summary>
	public sealed record Error( string FieldId, string? Label, string Message );

	/// <summary>The page's errors in the order their fields are declared, form-level errors first.</summary>
	public static IReadOnlyList<Error> List( ViewContext view )
	{
		var modelState = view.ViewData.ModelState;
		if ( modelState.IsValid || view.ViewData.Model is not { } model )
		{
			return [];
		}

		var root = view.HttpContext.RequestServices.GetRequiredService<IModelMetadataProvider>().GetMetadataForType( model.GetType() );

		return
		[
			.. modelState
				.Where( e => e.Value is { Errors.Count: > 0 } )
				.Select( e => ( e.Key, Entry: e.Value!, Field: FormFields.Find( root, e.Key ) ) )
				.OrderBy( e => e.Field?.Order ?? "", StringComparer.Ordinal )
				.SelectMany( e => e.Entry.Errors.Select( error => new Error(
					TagBuilder.CreateSanitizedId( e.Key, "_" ),
					( e.Field is null ? null : FormFields.SummaryLabel( e.Field.Metadata ) ),
					error.ErrorMessage ) ) )
		];
	}
}
