using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.ServicePages;

public sealed class PartiesModel( RtcDbContext db, SiteValuesCache valuesCache ) : PageModel
{
	/// <summary>Parties, then Birthday Parties, whichever exist.</summary>
	public IReadOnlyList<PriceGroups.Group> Groups { get; private set; } = [];

	/// <summary>Indoor, then Outdoor.</summary>
	public IReadOnlyList<PublicLayout.SiteInfo> Sites { get; private set; } = [];

	public async Task OnGetAsync()
	{
		var sites = await db.Sites.AsNoTracking().OrderBy( s => s.Id ).ToListAsync();
		var indoor = sites.Single( s => s.Code == "indoor" );

		Sites = [ .. sites.Select( PublicLayout.Info ) ];
		Groups = await PriceGroups.LoadAsync( db, indoor, valuesCache.Get( db ).Texts( indoor.Code ), Request.PathBase, PriceGroup.PartiesCode, PriceGroup.BirthdaysCode );
	}
}
