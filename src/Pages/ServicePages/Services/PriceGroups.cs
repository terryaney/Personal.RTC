using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Home;
using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.ServicePages;

/// <summary>The price groups a service page shows: the Pro Shop's own groups, or built-in service groups by code (RTC-07).</summary>
public static class PriceGroups
{
	/// <param name="BodyHtml">The group's Text, rendered; empty with none. A service's lead text, a shop group's note under its items.</param>
	/// <param name="Items">An item with no price shows its Note in the price's place, or is a line of text with neither.</param>
	/// <param name="From">The lowest price, "$30"; null with no prices.</param>
	/// <param name="Photos">The group's Service photos, in list order.</param>
	public sealed record Group( int Id, string? Code, string Name, string BodyHtml, IReadOnlyList<PriceLine> Items, string? From, IReadOnlyList<IndexModel.ClubPhoto> Photos );

	/// <param name="codes">The built-in groups to load, in this order; none loads the site's own groups in admin order.</param>
	public static async Task<IReadOnlyList<Group>> LoadAsync( RtcDbContext db, Site site, IReadOnlyDictionary<string, string?> values, string pathBase, params string[] codes )
	{
		var groups = await db.PriceGroups.AsNoTracking()
			.Where( g => g.SiteId == site.Id && !g.IsDeleted && ( codes.Length == 0 ? g.Code == null : codes.Contains( g.Code! ) ) )
			.OrderBy( g => g.Sort )
			.ToListAsync();

		if ( codes.Length > 0 ) groups = [ .. groups.OrderBy( g => Array.IndexOf( codes, g.Code ) ) ];

		var ids = groups.Select( g => g.Id ).ToList();
		var items = ( await db.PriceItems.AsNoTracking()
			.Where( i => ids.Contains( i.PriceGroupId ) && !i.IsDeleted )
			.OrderBy( i => i.Sort ).ThenBy( i => i.Id )
			.ToListAsync() ).ToLookup( i => i.PriceGroupId );
		var photos = ( await db.Photos.AsNoTracking()
			.Where( p => p.List == PhotoList.Service && p.PriceGroupId != null && ids.Contains( p.PriceGroupId.Value ) && p.Active && !p.MediaFile.IsDeleted )
			.OrderBy( p => p.Sort )
			.Select( p => new { GroupId = p.PriceGroupId!.Value, Photo = new IndexModel.ClubPhoto( "~/" + p.MediaFile.FilePath, "~/" + ( p.MediaFile.ThumbPath ?? p.MediaFile.FilePath ), p.MediaFile.Caption, p.MediaFile.Focus ) } )
			.ToListAsync() ).ToLookup( p => p.GroupId, p => p.Photo );

		return [ .. groups.Select( g => new Group(
			g.Id,
			g.Code,
			g.Name,
			string.IsNullOrWhiteSpace( g.Body ) ? "" : StaffText.Render( g.Body, values, false, pathBase ).Html,
			[ .. items[ g.Id ].Select( Line ) ],
			items[ g.Id ].Min( i => i.PriceCents ) is { } lowest ? ProgramCost.Money( lowest ) : null,
			[ .. photos[ g.Id ] ]
		) ) ];
	}

	private static PriceLine Line( PriceItem item ) => item.PriceCents is { } cents
		? new PriceLine( item.Label, null, ProgramCost.Money( cents ), null, Detail: item.Note )
		: new PriceLine( item.Label, null, item.Note, null, PriceIsText: item.Note is not null );
}
