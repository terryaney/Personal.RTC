using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Rtc.Web.Pages.Admin;

public sealed class PresentationModel( TimeProvider time ) : PageModel
{
	public IActionResult OnGet() => NotFound();

	public IActionResult OnPost( string feature, bool enabled, string returnUrl )
	{
		if ( !User.IsInRole( nameof( StaffRole.Admin ) ) ) return Forbid();
		if ( !ModelState.IsValid || !Url.IsLocalUrl( returnUrl ) ) return BadRequest();
		var cookie = feature switch
		{
			"merge" => PresentationSettings.MergeCookie,
			"membership" => PresentationSettings.MembershipCookie,
			_ => null
		};
		if ( cookie is null ) return BadRequest();

		Response.Cookies.Append( cookie, enabled ? "1" : "0", new CookieOptions
		{
			Path = Request.PathBase.HasValue ? Request.PathBase.Value : "/",
			HttpOnly = true, Secure = Request.IsHttps, SameSite = SameSiteMode.Lax,
			Expires = time.GetUtcNow().AddYears( 1 )
		} );
		return LocalRedirect( returnUrl );
	}
}
