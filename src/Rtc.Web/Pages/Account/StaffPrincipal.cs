using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Options;
using Rtc.Web.Infrastructure;

namespace Rtc.Web.Pages.Account;

public static class StaffPrincipal
{
	public static StaffMember? Find( RtcOptions options, string? email ) =>
		email is null ? null : options.Staff.FirstOrDefault( s => s.Email.Equals( email.Trim(), StringComparison.OrdinalIgnoreCase ) );

	public static ClaimsPrincipal Create( StaffMember staff ) =>
		new( new ClaimsIdentity(
			[
				new Claim( ClaimTypes.Email, staff.Email ),
				new Claim( ClaimTypes.Name, staff.Name ),
				new Claim( ClaimTypes.Role, staff.Role.ToString() )
			],
			CookieAuthenticationDefaults.AuthenticationScheme ) );

	/// <summary>Signs out anyone taken off the staff list, and picks up a changed name or role.</summary>
	public static async Task ValidateAsync( CookieValidatePrincipalContext context )
	{
		var options = context.HttpContext.RequestServices.GetRequiredService<IOptionsMonitor<RtcOptions>>().CurrentValue;
		var principal = context.Principal;
		var staff = Find( options, principal?.FindFirstValue( ClaimTypes.Email ) );
		if ( principal is null || staff is null )
		{
			context.RejectPrincipal();
			await context.HttpContext.SignOutAsync( CookieAuthenticationDefaults.AuthenticationScheme );
			return;
		}

		if ( principal.FindFirstValue( ClaimTypes.Name ) != staff.Name || !principal.IsInRole( staff.Role.ToString() ) )
		{
			context.ReplacePrincipal( Create( staff ) );
			context.ShouldRenew = true;
		}
	}
}
