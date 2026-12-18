using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Rtc.Web.Pages.Pros;

public sealed class ProModel( RtcDbContext db, SiteValuesCache valuesCache ) : PageModel
{
	public int Id { get; private set; }

	public ProPage ProPage { get; private set; } = null!;

	public async Task<IActionResult> OnGetAsync( string slug )
	{
		var pros = await ProCards.ActiveAsync( db );
		var pro = pros.SingleOrDefault( p => string.Equals( p.Slug, slug, StringComparison.OrdinalIgnoreCase ) );
		if ( pro is null ) return NotFound();

		Id = pro.Id;
		ProPage = await ProPage.LoadAsync( db, valuesCache.Get( db ), Request.PathBase, pro, pros );

		return Page();
	}
}
