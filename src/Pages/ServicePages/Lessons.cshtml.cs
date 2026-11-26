using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.ServicePages;

public sealed class LessonsModel( RtcDbContext db, SiteValuesCache valuesCache ) : PageModel
{
	/// <param name="Path">The pro's page, app-relative.</param>
	/// <param name="PhotoUrl">App-relative; null with no photo.</param>
	/// <param name="Line">The role, else "Since 2002"; null with neither.</param>
	public sealed record ProCard( string Name, string Path, string? PhotoUrl, string? Line );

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
		Pros = await db.Pros.AsNoTracking()
			.Where( p => p.Active && !p.IsDeleted )
			.OrderBy( p => p.Sort ).ThenBy( p => p.Id )
			.Select( p => new ProCard(
				p.Name,
				"~/pros/" + p.Slug,
				p.Photo != null && !p.Photo.IsDeleted ? "~/" + p.Photo.FilePath : null,
				p.Role ?? ( p.StartYear != null ? "Since " + p.StartYear : null )
			) )
			.ToListAsync();

		return Page();
	}
}
