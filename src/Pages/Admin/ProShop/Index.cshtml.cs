using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.History;

namespace Rtc.Web.Pages.Admin.ProShop;

public sealed class IndexModel( RtcDbContext db, TimeProvider time ) : PageModel
{
	public const string Title = "Pro Shop";

	/// <summary>A price group; <paramref name="LastChangedAt"/> is the latest save on the group or its items, null when none since the import.</summary>
	/// <param name="UsedIn">The page texts and code that use the group's or its items' values.</param>
	public sealed record GroupRow( int Id, string Name, int ItemCount, DateTime? LastChangedAt, string? LastChangedBy, IReadOnlyList<DataValues.UseLocation> UsedIn );

	public string SiteCode { get; private set; } = "";

	public IReadOnlyList<GroupRow> Groups { get; private set; } = [];

	public DataKeyUsage Usage { get; private set; } = new( Title, [] );

	public async Task OnGetAsync()
	{
		SiteCode = AdminSite.FromRoute( HttpContext )!;

		var uses = await DataValues.LoadUsesAsync( db );
		var groups = await ProShopGroups( SiteCode )
			.AsNoTracking()
			.OrderBy( g => g.Sort ).ThenBy( g => g.Id )
			.Select( g => new
			{
				g.Id,
				g.Name,
				g.Key,
				ItemCount = db.PriceItems.Count( i => i.PriceGroupId == g.Id && !i.IsDeleted ),
				Last = db.ContentHistory
					.Where( h => ( h.TableName == nameof( PriceGroup ) && h.RowId == g.Id )
						|| ( h.TableName == nameof( PriceItem ) && db.PriceItems.Any( i => i.Id == h.RowId && i.PriceGroupId == g.Id ) ) )
					.OrderByDescending( h => h.ChangedAt )
					.Select( h => new { h.ChangedAt, h.ChangedBy } )
					.FirstOrDefault()
			} )
			.Select( g => new { g.Id, g.Name, g.Key, g.ItemCount, LastChangedAt = g.Last == null ? (DateTime?)null : g.Last.ChangedAt, LastChangedBy = g.Last == null ? null : g.Last.ChangedBy } )
			.ToListAsync();

		Groups =
		[
			.. groups.Select( g => new GroupRow(
				g.Id, g.Name, g.ItemCount, g.LastChangedAt, g.LastChangedBy,
				DataValues.UsedUnder( uses, g.Key is null ? null : $"{SiteCode}.{g.Key}." )
			) )
		];

		Usage = await DataKeyUsage.LoadAsync( db, uses, Title, [ .. groups.Where( g => g.Key is not null ).Select( g => $"{SiteCode}.{g.Key}." ) ], Request.PathBase );
	}

	public async Task<IActionResult> OnPostSortAsync( [FromBody] int[] ids )
	{
		var groups = await ProShopGroups( AdminSite.FromRoute( HttpContext )! ).ToListAsync();

		if ( !RowOrder.Apply( groups, ids, g => g.Id, ( g, sort ) => g.Sort = sort ) )
		{
			TempData[ "Error" ] = RowOrder.StaleMessage;
			return new ConflictResult();
		}

		await db.SaveChangesAsync();

		return new NoContentResult();
	}

	public async Task<IActionResult> OnPostDeleteAsync( int id )
	{
		var group = await ProShopGroups( AdminSite.FromRoute( HttpContext )! ).SingleOrDefaultAsync( g => g.Id == id );

		if ( group is null ) return NotFound();

		var itemCount = await db.PriceItems.CountAsync( i => i.PriceGroupId == id && !i.IsDeleted );

		group.IsDeleted = true;
		ContentHistoryWriter.AddChanges( db, group, Title, group.Name, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ), HistoryAction.Deleted );
		await db.SaveChangesAsync();

		TempData[ "Message" ] = itemCount == 0
			? $"Deleted the {group.Name} group. View History can restore it."
			: $"Deleted the {group.Name} group and its {Items( itemCount )}. View History can restore them.";

		return RedirectToPage();
	}

	public static string Items( int count ) => count == 1 ? "1 item" : $"{count} items";

	/// <summary>The site's groups shown on Pro Shop: not deleted and not a service's.</summary>
	private IQueryable<PriceGroup> ProShopGroups( string siteCode ) =>
		db.PriceGroups.Where( g => g.Site.Code == siteCode && g.ServiceId == null && !g.IsDeleted );
}
