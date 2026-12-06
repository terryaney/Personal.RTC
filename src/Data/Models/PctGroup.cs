namespace Rtc.Web.Data;

/// <summary>A Permanent Court Time group at a site: it buys its court time for the season, so its bookings name the group, not players (RTC-04 "PCT groups").</summary>
public class PctGroup
{
	/// <summary>What the public sees for a PCT booking with no group, or a group whose name isn't shown.</summary>
	public const string DefaultLabel = "PCT";

	public int Id { get; set; }
	public int SiteId { get; set; }
	public Site Site { get; set; } = null!;
	public required string Name { get; set; }
	/// <summary>"Display Name in Bookings": the public schedule shows <see cref="Name"/> instead of "PCT".</summary>
	public bool DisplayName { get; set; }
	/// <summary>Its members, in the order staff added them (by <see cref="PctGroupMember.Id"/>); never guests.</summary>
	public List<PctGroupMember> Members { get; set; } = [];
	public bool IsDeleted { get; set; }

	/// <returns>The group's name when it's shown publicly, otherwise "PCT"; "PCT" for No Group.</returns>
	public static string PublicLabel( PctGroup? group ) => group is { DisplayName: true } ? group.Name : DefaultLabel;
}
