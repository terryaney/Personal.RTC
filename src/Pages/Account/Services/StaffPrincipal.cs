using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Options;

namespace Rtc.Web.Pages.Account;

public static class StaffPrincipal
{
	public static StaffMember? Find( RtcOptions options, string? email ) =>
		email is null ? null : options.Staff.FirstOrDefault( s => s.Email.Equals( email.Trim(), StringComparison.OrdinalIgnoreCase ) );

	public static ClaimsPrincipal Create( StaffMember staff ) =>
		new(
			new ClaimsIdentity(
				[
					new Claim( ClaimTypes.Email, staff.Email ),
					new Claim( ClaimTypes.Name, staff.Name ),
					.. RoleNames( staff ).Select( r => new Claim( ClaimTypes.Role, r ) )
				],
				CookieAuthenticationDefaults.AuthenticationScheme
			)
		);

	/// <summary>Signs out anyone taken off the staff list, and picks up a changed name or role; a member's sign-in is checked against the directory.</summary>
	public static async Task ValidateAsync( CookieValidatePrincipalContext context )
	{
		var options = context.HttpContext.RequestServices.GetRequiredService<IOptionsMonitor<RtcOptions>>().CurrentValue;
		var principal = context.Principal;

		if ( principal?.MemberId() is { } memberId )
		{
			await MemberPrincipal.ValidateAsync( context, memberId );
			return;
		}

		var staff = Find( options, principal?.FindFirstValue( ClaimTypes.Email ) );

		if ( principal is null || staff is null )
		{
			context.RejectPrincipal();
			await context.HttpContext.SignOutAsync( CookieAuthenticationDefaults.AuthenticationScheme );
			return;
		}

		var roles = principal.FindAll( ClaimTypes.Role ).Select( c => c.Value ).ToHashSet();

		if ( principal.FindFirstValue( ClaimTypes.Name ) != staff.Name || !roles.SetEquals( RoleNames( staff ) ) )
		{
			context.ReplacePrincipal( Create( staff ) );
			context.ShouldRenew = true;
		}
	}

	private static IEnumerable<string> RoleNames( StaffMember staff ) => staff.Roles.Distinct().Select( r => r.ToString() );
}
