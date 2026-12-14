using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Account;

/// <summary>A member signed in with their directory email: no staff roles, only their own reservations (RTC-03 "Who signs in").</summary>
public static class MemberPrincipal
{
	public const string MemberClaim = "rtc:member";

	/// <returns>The unmerged member with a membership at either site whose email matches; the lowest id when several share it.</returns>
	public static Task<Member?> FindAsync( RtcDbContext db, string? email, CancellationToken cancellationToken = default )
	{
		var lower = email?.Trim().ToLowerInvariant();
		if ( string.IsNullOrEmpty( lower ) ) return Task.FromResult<Member?>( null );

		return db.Members.AsNoTracking()
			.Where( m => m.Email != null && m.Email.ToLower() == lower && m.MergedIntoMemberId == null && m.Memberships.Any() )
			.OrderBy( m => m.Id )
			.FirstOrDefaultAsync( cancellationToken );
	}

	public static ClaimsPrincipal Create( Member member ) =>
		new(
			new ClaimsIdentity(
				[
					new Claim( ClaimTypes.Email, member.Email!.Trim() ),
					new Claim( ClaimTypes.Name, Name( member ) ),
					new Claim( MemberClaim, member.Id.ToString( System.Globalization.CultureInfo.InvariantCulture ) )
				],
				CookieAuthenticationDefaults.AuthenticationScheme
			)
		);

	/// <returns>The signed-in member's id; null for staff or the public.</returns>
	public static int? MemberId( this ClaimsPrincipal user ) =>
		int.TryParse( user.FindFirstValue( MemberClaim ), System.Globalization.CultureInfo.InvariantCulture, out var id ) ? id : null;

	/// <returns>Signed in from the staff list in appsettings.</returns>
	public static bool IsStaff( this ClaimsPrincipal user ) => user.Identity?.IsAuthenticated == true && user.MemberId() is null;

	/// <summary>Signs out a member who was merged, lost every membership or changed email; picks up a changed name.</summary>
	public static async Task ValidateAsync( CookieValidatePrincipalContext context, int memberId )
	{
		var db = context.HttpContext.RequestServices.GetRequiredService<RtcDbContext>();
		var member = await db.Members.AsNoTracking().SingleOrDefaultAsync( m => m.Id == memberId && m.MergedIntoMemberId == null && m.Memberships.Any() );
		var email = context.Principal?.FindFirstValue( ClaimTypes.Email );

		if ( member is null || !string.Equals( member.Email?.Trim(), email, StringComparison.OrdinalIgnoreCase ) )
		{
			context.RejectPrincipal();
			await context.HttpContext.SignOutAsync( CookieAuthenticationDefaults.AuthenticationScheme );
			return;
		}

		if ( context.Principal!.FindFirstValue( ClaimTypes.Name ) != Name( member ) )
		{
			context.ReplacePrincipal( Create( member ) );
			context.ShouldRenew = true;
		}
	}

	private static string Name( Member member ) => $"{member.FirstName} {member.LastName}";
}
