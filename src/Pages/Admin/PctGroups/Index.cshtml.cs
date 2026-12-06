using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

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
			.Select( g => new
			{
				Group = g,
				Names = g.Members.OrderBy( m => m.Id ).Select( m => m.Member.FirstName + " " + m.Member.LastName ).ToList(),
				Upcoming = db.Bookings.Count( b => b.PctGroupId == g.Id && b.Date >= today )
			} )
			.ToListAsync();

		Groups =
		[
			.. groups.Select( g => new GroupRow(
				g.Group.Id,
				g.Group.Name,
				g.Group.DisplayName,
				string.Join( ", ", g.Names ),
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
		await db.SaveChangesAsync();

		TempData[ "Message" ] = $"Deleted {group.Name}.";

		return RedirectToPage();
	}

	/// <returns>The row menu's delete warning: a group's bookings keep it after it's deleted.</returns>
	public static string DeleteWarning( GroupRow group ) => group.Upcoming switch
	{
		0 => $"{group.Name} will no longer be offered for Permanent Court Time.",
		1 => $"{group.Name} will no longer be offered for Permanent Court Time. Its upcoming booking keeps the group.",
		_ => $"{group.Name} will no longer be offered for Permanent Court Time. Its {group.Upcoming} upcoming bookings keep the group."
	};
}
