using System.Text.Json;

namespace Rtc.Web.Pages.Admin.Members;

public static class MemberEdits
{
	public static Dictionary<string, string?> Snapshot( Member member, IReadOnlyList<MemberModel.SiteLine> sites )
	{
		var values = new Dictionary<string, string?>
		{
			["First Name"] = member.FirstName, ["Last Name"] = member.LastName, ["Email"] = member.Email, ["Phone"] = member.Phone,
			["Display My Name on Reservations"] = member.DisplayMyName ? "Yes" : "No"
		};
		foreach ( var site in sites )
		{
			var membership = member.Memberships.SingleOrDefault( m => m.SiteId == site.SiteId );
			var due = site.Dues.SingleOrDefault( d => d.Id == membership?.MembershipDueId );
			var primary = site.Primaries.FirstOrDefault( p => p.MemberId == membership?.PrimaryMemberId )?.Name;
			primary ??= membership?.PrimaryMember is { } person ? $"{person.FirstName} {person.LastName}" : null;
			if ( membership?.IsPrimary == true ) primary = "This Person Is the Primary";
			values[ $"{site.Name} Membership" ] = due?.Label ?? Data.Membership.GuestLabel;
			values[ $"{site.Name} No Charge" ] = membership?.NoCharge == true ? "Yes" : "No";
			values[ $"{site.Name} Primary Member" ] = primary;
		}
		return values;
	}

	public static void Record( RtcDbContext db, Member member, Dictionary<string, string?> before, Dictionary<string, string?> after, string who, DateTime when, bool adding = false, bool deleting = false )
	{
		var keys = before.Keys.Union( after.Keys ).Where( k => before.GetValueOrDefault( k ) != after.GetValueOrDefault( k ) ).ToList();
		if ( keys.Count == 0 ) return;

		db.ContentHistory.Add( new ContentHistory
		{
			TableName = nameof( Member ), RowId = member.Id, PageTitle = IndexModel.Title, ItemName = $"{member.FirstName} {member.LastName}",
			Action = deleting ? HistoryAction.Deleted : adding ? HistoryAction.Added : HistoryAction.Modified, ChangedBy = who, ChangedAt = when,
			BeforeJson = JsonSerializer.Serialize( keys.ToDictionary( k => k, k => before.GetValueOrDefault( k ) ) ),
			AfterJson = JsonSerializer.Serialize( keys.ToDictionary( k => k, k => after.GetValueOrDefault( k ) ) )
		} );
	}
}
