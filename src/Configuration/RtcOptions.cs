namespace Rtc.Web.Configuration;

public sealed class RtcOptions
{
	public const string SectionName = "Rtc";

	/// <summary>Folder holding rtc.db, media/ and logs/; kept outside the deploy folder.</summary>
	public string DataPath { get; set; } = "";

	/// <summary>Everyone who can sign in; reloaded when appsettings changes.</summary>
	public List<StaffMember> Staff { get; set; } = [];

	public EmailOptions Email { get; set; } = new EmailOptions();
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

/// <summary>Bookings makes bookings; Content edits every admin page and uploads media; Admin does everything.</summary>
public enum StaffRole { Bookings, Content, Admin }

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
		( "/admin", StaffRole.Content )
	];

	public static bool CanOpenAdmin( System.Security.Claims.ClaimsPrincipal user, PathString path )
	{
		if ( string.Equals( path.Value?.TrimEnd( '/' ), "/admin/club", StringComparison.OrdinalIgnoreCase ) ) return user.EditsContent() || user.MakesBookings();

		var role = AreaRoles.First( a => path.StartsWithSegments( a.PathPrefix ) ).Role;
		return user.IsInRole( nameof( StaffRole.Admin ) ) || user.IsInRole( role.ToString() );
	}

	public static bool EditsContent( this StaffMember staff ) => staff.Roles.Any( r => r is StaffRole.Admin or StaffRole.Content );

	public static bool EditsContent( this System.Security.Claims.ClaimsPrincipal user ) => ContentRoles.Any( user.IsInRole );

	public static bool MakesBookings( this System.Security.Claims.ClaimsPrincipal user ) => BookingsRoles.Any( user.IsInRole );
}

public sealed class StaffMember
{
	public string Email { get; set; } = "";
	public string Name { get; set; } = "";
	public List<StaffRole> Roles { get; set; } = [];

	/// <summary>The slug of the pro this staff person is, so My Bookings lists the lessons and parties they instruct; null for none.</summary>
	public string? Pro { get; set; }
}
