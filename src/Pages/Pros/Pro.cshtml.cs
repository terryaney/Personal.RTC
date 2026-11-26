using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.ServicePages;
using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.Pros;

public sealed class ProModel( RtcDbContext db, SiteValuesCache valuesCache ) : PageModel
{
	public int Id { get; private set; }

	public string FirstName { get; private set; } = "";

	public ProProfile Profile { get; private set; } = null!;

	public IReadOnlyList<ProBio.Section> Sections { get; private set; } = [];

	/// <summary>Every pro shown, this one marked.</summary>
	public IReadOnlyList<ProCard> Pros { get; private set; } = [];

	public PublicLayout.SiteInfo Indoor { get; private set; } = null!;

	/// <summary>The Private Lessons group's prices; null when the group is gone.</summary>
	public PriceGroups.Group? Lessons { get; private set; }

	public async Task<IActionResult> OnGetAsync( string slug )
	{
		var pros = await ProCards.ActiveAsync( db );
		var pro = pros.SingleOrDefault( p => string.Equals( p.Slug, slug, StringComparison.OrdinalIgnoreCase ) );
		if ( pro is null ) return NotFound();

		var indoor = await db.Sites.AsNoTracking().SingleAsync( s => s.Code == "indoor" );
		var cache = valuesCache.Get( db );
		string pathBase = Request.PathBase;

		Id = pro.Id;
		FirstName = ProCards.FirstName( pro.Name );
		Profile = ProProfile.For( pro );
		Sections = ProBio.For( pro.Bio, cache.Texts( null ), pathBase );
		Pros = [ .. pros.Select( p => ProCards.For( p, p.Id == pro.Id ) ) ];
		Indoor = PublicLayout.Info( indoor );
		Lessons = ( await PriceGroups.LoadAsync( db, indoor, cache.Texts( indoor.Code ), pathBase, PriceGroup.PrivatesCode ) ).FirstOrDefault();

		return Page();
	}
}
