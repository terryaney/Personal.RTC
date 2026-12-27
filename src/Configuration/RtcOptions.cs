using Rtc.Web.Pages.Account;

namespace Rtc.Web.Configuration;

public sealed class RtcOptions
{
	public const string SectionName = "Rtc";

	/// <summary>Folder holding rtc.db, media/ and logs/; kept outside the deploy folder.</summary>
	public string DataPath { get; set; } = "";

	/// <summary>Everyone who can sign in; reloaded when appsettings changes.</summary>
	public List<StaffMember> Staff { get; set; } = [];

	public EmailOptions Email { get; set; } = new EmailOptions();

	/// <summary>False hides open court times and every way to them from everyone but signed-in staff.</summary>
	public bool CourtAvailability { get; set; } = true;

	/// <summary>False lets only staff sign in, and signs out members already signed in.</summary>
	public bool MemberSignIn { get; set; } = true;

	public bool ShowsCourts( System.Security.Claims.ClaimsPrincipal user ) => CourtAvailability || user.IsStaff();
}

public class EmailOptions
{
	/// <summary>
	/// Staff address blind-copied on member booking emails; blank sends none.
	/// </summary>
	public string BookingsBcc { get; set; } = "";

	/// <summary>
	/// Every email goes to this address instead, with no Bcc, so development never mails members; blank sends to the real
	/// recipient.
	/// </summary>
	public string RedirectAddress { get; set; } = "";
}

/// <summary>Bookings makes bookings; Content edits every admin page and uploads media; Accounting reviews staff hours; Admin does everything.</summary>
public enum StaffRole { Bookings, Content, Accounting, Admin }

public static class StaffPolicies
{
	/// <summary>The admin pages: Admin or Content.</summary>
	public const string Content = "Content";
	public const string AdminPages = "AdminPages";

	public static readonly string[] ContentRoles = [ nameof( StaffRole.Admin ), nameof( StaffRole.Content ) ];

	/// <summary>Making bookings and seeing every name on Court Availability: Admin or Bookings.</summary>
	public const string Bookings = "Bookings";

	public static readonly string[] BookingsRoles = [ nameof( StaffRole.Admin ), nameof( StaffRole.Bookings ) ];

	/// <summary>The role each staff area's policy needs, by path prefix, for the 403 page; matches the folder policies in Program.cs.</summary>
	public static readonly (string PathPrefix, StaffRole Role)[] AreaRoles =
	[
		( "/admin/club/members", StaffRole.Bookings ),
		( "/admin/club/reports", StaffRole.Admin ),
		( "/admin/accounting", StaffRole.Accounting ),
		( "/admin", StaffRole.Content )
	];

	/// <summary>Open to any role that logs its own hours, so it isn't in <see cref="AreaRoles"/>.</summary>
	public const string EmployeesPath = "/admin/employees";

	public static bool CanOpenAdmin( System.Security.Claims.ClaimsPrincipal user, PathString path )
	{
		var page = path.Value?.TrimEnd( '/' );
		if ( string.Equals( page, "/admin", StringComparison.OrdinalIgnoreCase ) ) return user.IsStaff();
		if ( string.Equals( page, "/admin/club", StringComparison.OrdinalIgnoreCase ) ) return user.EditsContent() || user.MakesBookings();
		if ( path.StartsWithSegments( EmployeesPath ) ) return user.LogsHours();

		var role = AreaRoles.First( a => path.StartsWithSegments( a.PathPrefix ) ).Role;
		return user.IsInRole( nameof( StaffRole.Admin ) ) || user.IsInRole( role.ToString() );
	}

	public static bool EditsContent( this StaffMember staff ) => staff.Roles.Any( r => r is StaffRole.Admin or StaffRole.Content );

	public static bool EditsContent( this System.Security.Claims.ClaimsPrincipal user ) => ContentRoles.Any( user.IsInRole );

	public static bool MakesBookings( this System.Security.Claims.ClaimsPrincipal user ) => BookingsRoles.Any( user.IsInRole );

	/// <returns>Admin or Accounting, who review staff hours.</returns>
	public static bool DoesAccounting( this System.Security.Claims.ClaimsPrincipal user ) => user.IsInRole( nameof( StaffRole.Admin ) ) || user.IsInRole( nameof( StaffRole.Accounting ) );

	/// <returns>Staff signed in as themselves, not with a shared sign-in.</returns>
	public static bool LogsHours( this System.Security.Claims.ClaimsPrincipal user ) => user.IsStaff() && !user.HasClaim( c => c.Type == StaffPrincipal.SharedClaim );
}

public sealed class StaffMember
{
	public string Email { get; set; } = "";
	public string Name { get; set; } = "";
	public List<StaffRole> Roles { get; set; } = [];

	/// <summary>The slug of the pro this staff person is, so My Bookings lists the lessons and parties they instruct; null for none.</summary>
	public string? Pro { get; set; }

	/// <summary>A sign-in several people use, so it can't log anyone's hours.</summary>
	public bool Shared { get; set; }
}
