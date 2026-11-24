using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Rtc.Web.Pages.Admin.HomePage;

public sealed class IndexModel( RtcDbContext db, TimeProvider time, MediaLibrary media ) : PageModel
{
	public const string Title = "Home Page";

	private static readonly PhotoLists.Owner Carousel = new( PhotoList.Home );

	public PhotoLists.View? Photos { get; private set; }

	public async Task OnGetAsync() =>
		Photos = await PhotoLists.LoadAsync( db, media, Carousel, new Dictionary<string, string> { [ AdminSite.RouteKey ] = AdminSite.Club } );

	public async Task<IActionResult> OnPostAddPhotoAsync( PhotoLists.PhotoInput photoInput )
	{
		await PhotoLists.AddAsync( db, media, Carousel, photoInput.MediaFileId, TempData, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ) );

		return RedirectToPage();
	}

	public async Task<IActionResult> OnPostRemovePhotoAsync( int photoId )
	{
		if ( !await PhotoLists.RemoveAsync( db, Carousel, photoId, TempData, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ) ) ) return NotFound();

		return RedirectToPage();
	}

	public Task<IActionResult> OnPostSortPhotosAsync( [FromBody] int[] ids ) => PhotoLists.SortAsync( db, Carousel, ids, TempData );
}
