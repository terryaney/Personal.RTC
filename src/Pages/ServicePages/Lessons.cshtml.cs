using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Pros;
using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.ServicePages;

public sealed class LessonsModel( RtcDbContext db, SiteValuesCache valuesCache ) : PageModel
{
	public PriceGroups.Group Group { get; private set; } = null!;

	/// <summary>Indoor, then Outdoor.</summary>
	public IReadOnlyList<PublicLayout.SiteInfo> Sites { get; private set; } = [];

	public IReadOnlyList<ProCard> Pros { get; private set; } = [];

	public async Task<IActionResult> OnGetAsync()
	{
		var sites = await db.Sites.AsNoTracking().OrderBy( s => s.Id ).ToListAsync();
		var indoor = sites.Single( s => s.Code == "indoor" );

		var groups = await PriceGroups.LoadAsync( db, indoor, valuesCache.Get( db ).Texts( indoor.Code ), Request.PathBase, PriceGroup.PrivatesCode );
		if ( groups.Count == 0 ) return NotFound();

		Group = groups[ 0 ];
		Sites = [ .. sites.Select( PublicLayout.Info ) ];
		Pros = [ .. ( await ProCards.ActiveAsync( db ) ).Select( p => ProCards.For( p ) ) ];

		return Page();
	}
}
