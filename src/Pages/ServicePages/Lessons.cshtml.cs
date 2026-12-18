using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Rtc.Web.Pages.ServicePages;

public sealed class LessonsModel( RtcDbContext db, SiteValuesCache valuesCache ) : PageModel
{
	public LessonsPage LessonsPage { get; private set; } = null!;

	public async Task<IActionResult> OnGetAsync()
	{
		if ( await LessonsPage.LoadAsync( db, valuesCache.Get( db ), Request.PathBase ) is not { } page ) return NotFound();

		LessonsPage = page;

		return Page();
	}
}
