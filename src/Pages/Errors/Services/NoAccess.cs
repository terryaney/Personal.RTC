using System.Security.Claims;

namespace Rtc.Web.Pages.Errors;

/// <summary>The 403: the roles the sign-in has and the role the page needs (RTC-01, Error pages).</summary>
public static class NoAccess
{
	/// <param name="Roles">"Admin", "Content", "Bookings", in that order; empty when not signed in.</param>
	/// <param name="Needs">The role the page's area needs, or null when the path isn't in <see cref="StaffPolicies.AreaRoles"/>.</param>
	/// <param name="EditsContent">Whether the Staff Dashboard is open to this sign-in.</param>
	public sealed record View( bool SignedIn, IReadOnlyList<string> Roles, string? Needs, bool EditsContent );

	public static View For( ClaimsPrincipal user, PathString path )
	{
		var needs = StaffPolicies.AreaRoles.FirstOrDefault( a => path.StartsWithSegments( a.PathPrefix, StringComparison.OrdinalIgnoreCase ) );

		return new View(
			user.Identity?.IsAuthenticated == true,
			[ .. new[] { StaffRole.Admin, StaffRole.Content, StaffRole.Bookings }.Select( r => r.ToString() ).Where( user.IsInRole ) ],
			needs.PathPrefix is null ? null : needs.Role.ToString(),
			user.EditsContent()
		);
	}
}
