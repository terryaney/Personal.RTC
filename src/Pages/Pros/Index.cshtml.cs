using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.Pros;

public sealed class IndexModel( RtcDbContext db, SiteValuesCache valuesCache ) : PageModel
{
	public PublicLayout.SiteInfo Indoor { get; private set; } = null!;

	public IReadOnlyList<ProCards.Row> Rows { get; private set; } = [];

	public async Task OnGetAsync()
	{
		var indoor = await db.Sites.AsNoTracking().SingleAsync( s => s.Code == "indoor" );
		var values = valuesCache.Get( db ).Texts( null );
		string pathBase = Request.PathBase;

		Indoor = PublicLayout.Info( indoor );
		Rows = [ .. ( await ProCards.ActiveAsync( db ) ).Select( p => new ProCards.Row( ProCards.For( p ), ProBio.Teaching( ProBio.For( p.Bio, values, pathBase ) ) ) ) ];
	}
}
