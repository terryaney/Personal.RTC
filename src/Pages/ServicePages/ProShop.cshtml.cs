using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Home;
using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.ServicePages;

public sealed class ProShopModel( RtcDbContext db, SiteValuesCache valuesCache ) : PageModel
{
	/// <summary>In the Shop's photo over each column (Racquets, Apparel &amp; Shoes, Strings), by its Media file.</summary>
	private static readonly string[] ShopPhotoFiles =
	[
		"media/pro-shop/Gallery.ProShopImage3.jpg",
		"media/pro-shop/Gallery.ProShopImage2.jpg",
		"media/pro-shop/Gallery.ProShopImage1.jpg"
	];

	public PublicLayout.SiteInfo Site { get; private set; } = null!;

	public string? MapUrl { get; private set; }

	/// <summary>The Pro Shop's own price groups, in admin order.</summary>
	public IReadOnlyList<PriceGroups.Group> Groups { get; private set; } = [];

	/// <summary>Racquets, Apparel &amp; Shoes, Strings: each column's photo URL, app-relative; null when that file is gone from Media.</summary>
	public IReadOnlyList<string?> ShopPhotos { get; private set; } = [];

	/// <summary>The Indoor Site's Pro Shop photo list, in list order.</summary>
	public IReadOnlyList<IndexModel.ClubPhoto> Photos { get; private set; } = [];

	public async Task OnGetAsync()
	{
		var site = await db.Sites.AsNoTracking().SingleAsync( s => s.Code == "indoor" );
		var values = valuesCache.Get( db ).Texts( site.Code );

		Site = PublicLayout.Info( site );
		MapUrl = site.MapUrl;
		Groups = await PriceGroups.LoadAsync( db, site, values, Request.PathBase );

		var files = await db.MediaFiles.AsNoTracking()
			.Where( m => ShopPhotoFiles.Contains( m.FilePath ) && !m.IsDeleted )
			.Select( m => m.FilePath )
			.ToListAsync();
		ShopPhotos = [ .. ShopPhotoFiles.Select( f => files.Contains( f ) ? $"~/{f}" : null ) ];

		Photos = await db.Photos.AsNoTracking()
			.Where( p => p.List == PhotoList.Shop && p.SiteId == site.Id && p.Active && !p.MediaFile.IsDeleted )
			.OrderBy( p => p.Sort )
			.Select( p => new IndexModel.ClubPhoto( "~/" + p.MediaFile.FilePath, "~/" + ( p.MediaFile.ThumbPath ?? p.MediaFile.FilePath ), p.MediaFile.Caption ) )
			.ToListAsync();
	}
}
