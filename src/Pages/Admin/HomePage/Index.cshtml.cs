using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.Admin.HomePage;

public sealed class IndexModel( RtcDbContext db, MediaLibrary media ) : PageModel
{
	public const string Title = "Home Page";

	private static readonly PhotoLists.Owner Carousel = new( PhotoList.Home );

	public PhotoLists.View? Photos { get; private set; }

	public async Task OnGetAsync() =>
		Photos = await PhotoLists.LoadAsync( db, media, Carousel, new Dictionary<string, string> { [ AdminSite.RouteKey ] = AdminSite.Club } );

	public SitePreview SitePreview => new( "At the Club Preview", Url.Page( "/Admin/HomePage/Index", "SitePreview", new { site = AdminSite.Club } )!, Post: false, "How At the Club shows on the Home page." );

	public async Task<IActionResult> OnGetSitePreviewAsync()
	{
		var photos = await Rtc.Web.Pages.Home.IndexModel.ClubPhotosAsync( db );

		return photos.Count == 0
			? SitePreviewDocument.Nothing( this, "At the Club is hidden on the Home page until it has a photo." )
			: SitePreviewDocument.Result( this, "Public/_AtTheClubPreview", photos );
	}

	public async Task<IActionResult> OnPostAddPhotoAsync( PhotoLists.PhotoInput photoInput )
	{
		await PhotoLists.AddAsync( db, media, Carousel, photoInput.MediaFileId, TempData );

		return RedirectToPage();
	}

	public async Task<IActionResult> OnPostRemovePhotoAsync( int photoId )
	{
		if ( !await PhotoLists.RemoveAsync( db, Carousel, photoId, TempData ) ) return NotFound();

		return RedirectToPage();
	}

	public Task<IActionResult> OnPostSortPhotosAsync( [FromBody] int[] ids ) => PhotoLists.SortAsync( db, Carousel, ids, TempData );
}
