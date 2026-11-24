using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.History;

namespace Rtc.Web.Pages.Admin.ProShop;

public sealed class IndexModel( RtcDbContext db, TimeProvider time, MediaLibrary media ) : PageModel
{
	public const string Title = "Pro Shop";

	/// <summary>A price group; <paramref name="LastChangedAt"/> is the latest save on the group, its items or its photos, null when none since the import.</summary>
	/// <param name="UsedIn">The page texts and code that use the group's or its items' values.</param>
	public sealed record GroupRow( int Id, string Name, int ItemCount, DateTime? LastChangedAt, string? LastChangedBy, IReadOnlyList<DataValues.UseLocation> UsedIn );

	public string SiteCode { get; private set; } = "";

	/// <summary>The shop's own groups, which staff add and delete.</summary>
	public IReadOnlyList<GroupRow> Groups { get; private set; } = [];

	/// <summary>The built-in service groups, which can't be deleted.</summary>
	public IReadOnlyList<GroupRow> Services { get; private set; } = [];

	public DataKeyUsage Usage { get; private set; } = new( Title, [] );

	public PhotoLists.View? ShopPhotos { get; private set; }

	public async Task OnGetAsync()
	{
		SiteCode = AdminSite.FromRoute( HttpContext )!;

		var uses = await DataValues.LoadUsesAsync( db );
		var groups = await SiteGroups( SiteCode )
			.AsNoTracking()
			.OrderBy( g => g.Sort ).ThenBy( g => g.Id )
			.Select( g => new
			{
				g.Id,
				g.Name,
				g.Key,
				g.Code,
				ItemCount = db.PriceItems.Count( i => i.PriceGroupId == g.Id && !i.IsDeleted ),
				Last = db.ContentHistory
					.Where( h => ( h.TableName == nameof( PriceGroup ) && h.RowId == g.Id )
						|| ( h.TableName == nameof( PriceItem ) && db.PriceItems.Any( i => i.Id == h.RowId && i.PriceGroupId == g.Id ) )
						|| ( h.TableName == nameof( Photo ) && db.Photos.Any( p => p.Id == h.RowId && p.PriceGroupId == g.Id ) ) )
					.OrderByDescending( h => h.ChangedAt )
					.Select( h => new { h.ChangedAt, h.ChangedBy } )
					.FirstOrDefault()
			} )
			.Select( g => new { g.Id, g.Name, g.Key, g.Code, g.ItemCount, LastChangedAt = g.Last == null ? (DateTime?)null : g.Last.ChangedAt, LastChangedBy = g.Last == null ? null : g.Last.ChangedBy } )
			.ToListAsync();

		var rows = groups.Select( g => ( g.Code, Row: new GroupRow(
			g.Id, g.Name, g.ItemCount, g.LastChangedAt, g.LastChangedBy,
			DataValues.UsedUnder( uses, g.Key is null ? null : $"{SiteCode}.{g.Key}." )
		) ) ).ToList();

		Groups = [ .. rows.Where( r => r.Code is null ).Select( r => r.Row ) ];
		Services = [ .. rows.Where( r => r.Code is not null ).Select( r => r.Row ) ];

		Usage = await DataKeyUsage.LoadAsync( db, uses, Title, [ .. groups.Where( g => g.Key is not null ).Select( g => $"{SiteCode}.{g.Key}." ) ], Request.PathBase );
		ShopPhotos = await PhotoLists.LoadAsync( db, media, await ShopListAsync(), new Dictionary<string, string> { [ AdminSite.RouteKey ] = SiteCode } );
	}

	public async Task<IActionResult> OnPostAddPhotoAsync( PhotoLists.PhotoInput photoInput )
	{
		await PhotoLists.AddAsync( db, media, await ShopListAsync(), photoInput.MediaFileId, TempData, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ) );

		return RedirectToPage();
	}

	public async Task<IActionResult> OnPostRemovePhotoAsync( int photoId )
	{
		if ( !await PhotoLists.RemoveAsync( db, await ShopListAsync(), photoId, TempData, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ) ) ) return NotFound();

		return RedirectToPage();
	}

	public async Task<IActionResult> OnPostSortPhotosAsync( [FromBody] int[] ids ) =>
		await PhotoLists.SortAsync( db, await ShopListAsync(), ids, TempData );

	public Task<IActionResult> OnPostSortAsync( [FromBody] int[] ids ) =>
		SortAsync( SiteGroups( AdminSite.FromRoute( HttpContext )! ).Where( g => g.Code == null ), ids );

	public Task<IActionResult> OnPostSortServicesAsync( [FromBody] int[] ids ) =>
		SortAsync( SiteGroups( AdminSite.FromRoute( HttpContext )! ).Where( g => g.Code != null ), ids );

	public async Task<IActionResult> OnPostDeleteAsync( int id )
	{
		var group = await SiteGroups( AdminSite.FromRoute( HttpContext )! ).SingleOrDefaultAsync( g => g.Id == id && g.Code == null );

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

	private async Task<IActionResult> SortAsync( IQueryable<PriceGroup> listed, int[] ids )
	{
		var groups = await listed.ToListAsync();

		if ( !RowOrder.Apply( groups, ids, g => g.Id, ( g, sort ) => g.Sort = sort ) )
		{
			TempData[ "Error" ] = RowOrder.StaleMessage;
			return new ConflictResult();
		}

		await db.SaveChangesAsync();

		return new NoContentResult();
	}

	private async Task<PhotoLists.Owner> ShopListAsync()
	{
		var code = AdminSite.FromRoute( HttpContext );

		return new( PhotoList.Shop, await db.Sites.SingleAsync( s => s.Code == code ) );
	}

	/// <summary>The site's groups that aren't deleted: the shop's and the built-in services.</summary>
	private IQueryable<PriceGroup> SiteGroups( string siteCode ) =>
		db.PriceGroups.Where( g => g.Site.Code == siteCode && !g.IsDeleted );
}
