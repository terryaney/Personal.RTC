namespace Rtc.Web.Configuration;

public sealed class RtcOptions
{
	public const string SectionName = "Rtc";

	/// <summary>Folder holding rtc.db, media/ and logs/; kept outside the deploy folder.</summary>
	public string DataPath { get; set; } = "";

	/// <summary>Everyone who can sign in; reloaded when appsettings changes.</summary>
	public List<StaffMember> Staff { get; set; } = [];
}

/// <summary>Bookings makes bookings; Content edits every admin page and uploads media; Admin does everything.</summary>
public enum StaffRole { Bookings, Content, Admin }

public static class StaffPolicies
{
	/// <summary>The admin pages: Admin or Content.</summary>
	public const string Content = "Content";

	public static readonly string[] ContentRoles = [ nameof( StaffRole.Admin ), nameof( StaffRole.Content ) ];

	/// <summary>The role each staff area's policy needs, by path prefix, for the 403 page; matches the folder policies in Program.cs.</summary>
	public static readonly (string PathPrefix, StaffRole Role)[] AreaRoles = [ ( "/admin", StaffRole.Content ) ];

	public static bool EditsContent( this StaffMember staff ) => staff.Roles.Any( r => r is StaffRole.Admin or StaffRole.Content );

	public static bool EditsContent( this System.Security.Claims.ClaimsPrincipal user ) => ContentRoles.Any( user.IsInRole );
}

public sealed class StaffMember
{
	public string Email { get; set; } = "";
	public string Name { get; set; } = "";
	public List<StaffRole> Roles { get; set; } = [];
}
