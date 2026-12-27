using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Rtc.Web.Pages.Errors;

[IgnoreAntiforgeryToken]
public sealed class StatusModel( RtcDbContext db, TimeProvider time, Microsoft.Extensions.Options.IOptionsMonitor<RtcOptions> options ) : PageModel
{
	public PageNotFound.View? Missing { get; private set; }

	public NoAccess.View? Forbidden { get; private set; }

	public Task<IActionResult> OnGetAsync( int code ) => ShowAsync( code );

	// The status code pages middleware re-executes with the original method, so a POST that missed lands here.
	public Task<IActionResult> OnPostAsync( int code ) => ShowAsync( code );

	private async Task<IActionResult> ShowAsync( int code )
	{
		var original = HttpContext.Features.Get<IStatusCodeReExecuteFeature>();

		// Only a browser opening a page asks for text/html; a script's fetch or a missing image, script or stylesheet keeps the bare status.
		if ( !Request.GetTypedHeaders().Accept.Any( a => a.MediaType.Equals( "text/html", StringComparison.OrdinalIgnoreCase ) ) ) return StatusCode( code );

		switch ( code )
		{
			case StatusCodes.Status404NotFound:
				Missing = await PageNotFound.LoadAsync( db, time, original is null ? ( Request.PathBase + Request.Path ).ToString() : original.OriginalPathBase + original.OriginalPath, options.CurrentValue.ShowsCourts( User ) );
				break;

			case StatusCodes.Status403Forbidden:
				Forbidden = NoAccess.For( User, original is null ? Request.Path : new PathString( original.OriginalPath ) );
				break;

			default:
				return StatusCode( code );
		}

		Response.StatusCode = code;
		return Page();
	}
}
