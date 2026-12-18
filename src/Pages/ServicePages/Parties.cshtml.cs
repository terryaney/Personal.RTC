using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Rtc.Web.Pages.ServicePages;

public sealed class PartiesModel( RtcDbContext db, SiteValuesCache valuesCache ) : PageModel
{
	public PartiesPage PartiesPage { get; private set; } = null!;

	public async Task OnGetAsync() =>
		PartiesPage = await PartiesPage.LoadAsync( db, valuesCache.Get( db ), Request.PathBase );
}
