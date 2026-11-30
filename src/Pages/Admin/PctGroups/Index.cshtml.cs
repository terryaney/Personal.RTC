using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.History;

namespace Rtc.Web.Pages.Admin.PctGroups;

public sealed class IndexModel( RtcDbContext db, TimeProvider time ) : PageModel
{
	public const string Title = "PCT Groups";

	/// <param name="Members">"Pat Quinlan, Lee Ford", in the order staff added them.</param>
	/// <param name="Upcoming">The group's bookings from today on.</param>
	public sealed record GroupRow( int Id, string Name, bool DisplayName, string Members, int Upcoming );

	public string SiteCode { get; private set; } = "";

	public IReadOnlyList<GroupRow> Groups { get; private set; } = [];

	public async Task OnGetAsync()
	{
		SiteCode = AdminSite.FromRoute( HttpContext )!;
		var today = ClubTime.Today( time );

		var groups = await db.PctGroups.AsNoTracking()
			.Where( g => g.Site.Code == SiteCode && !g.IsDeleted )
			.OrderBy( g => g.Name )
			.Select( g => new { Group = g, Upcoming = db.Bookings.Count( b => b.PctGroupId == g.Id && b.CancelledAt == null && b.Date >= today ) } )
			.ToListAsync();

		var ids = groups.SelectMany( g => g.Group.MemberIds ).Distinct().ToList();
		var names = await db.Members.AsNoTracking().Where( m => ids.Contains( m.Id ) ).ToDictionaryAsync( m => m.Id, m => $"{m.FirstName} {m.LastName}" );

		Groups =
		[
			.. groups.Select( g => new GroupRow(
				g.Group.Id,
				g.Group.Name,
				g.Group.DisplayName,
				string.Join( ", ", g.Group.MemberIds.Where( names.ContainsKey ).Select( id => names[ id ] ) ),
				g.Upcoming
			) )
		];
	}

	public async Task<IActionResult> OnPostDeleteAsync( int id )
	{
		var code = AdminSite.FromRoute( HttpContext );
		var group = await db.PctGroups.SingleOrDefaultAsync( g => g.Id == id && g.Site.Code == code && !g.IsDeleted );

		if ( group is null ) return NotFound();

		group.IsDeleted = true;
		ContentHistoryWriter.AddChanges( db, group, Title, group.Name, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ), HistoryAction.Deleted );
		await db.SaveChangesAsync();

		TempData[ "Message" ] = $"Deleted {group.Name}. View History can restore it.";

		return RedirectToPage();
	}

	/// <returns>The row menu's delete warning: a group's bookings keep it after it's deleted.</returns>
	public static string DeleteWarning( GroupRow group ) => group.Upcoming switch
	{
		0 => $"{group.Name} will no longer be offered for Permanent Court Time. View History can restore it.",
		1 => $"{group.Name} will no longer be offered for Permanent Court Time. Its upcoming booking keeps the group. View History can restore it.",
		_ => $"{group.Name} will no longer be offered for Permanent Court Time. Its {group.Upcoming} upcoming bookings keep the group. View History can restore it."
	};
}
