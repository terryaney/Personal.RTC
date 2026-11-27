using Microsoft.AspNetCore.Mvc.RazorPages;
using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.Events;

public sealed class IndexModel( RtcDbContext db, TimeProvider time, SiteValuesCache valuesCache ) : PageModel
{
	public IReadOnlyList<EventTile> ComingUp { get; private set; } = [];

	/// <summary>This calendar year's past dates, latest first.</summary>
	public IReadOnlyList<EventAlbum> EarlierThisYear { get; private set; } = [];

	/// <summary>Last calendar year's dates with photos or a Closing Summary, latest first.</summary>
	public IReadOnlyList<EventAlbum> LastYear { get; private set; } = [];

	public PhotoViewer Viewer { get; private set; } = new( [] );

	public async Task OnGetAsync()
	{
		var today = ClubTime.Today( time );
		var dates = await EventList.LoadAsync( db, valuesCache.Get( db ), Request.PathBase, today );
		var thisYear = EventList.PastIn( dates, today.Year );
		var lastYear = EventList.PastIn( dates, today.Year - 1 ).Where( d => d.Photos.Count > 0 || d.SummaryHtml != "" ).ToList();

		ComingUp = [ .. EventList.ComingUp( dates ).Select( d => EventTile.For( d, today ) ) ];
		EarlierThisYear = [ .. thisYear.Select( d => EventAlbum.For( d, Random.Shared ) ) ];
		LastYear = [ .. lastYear.Select( d => EventAlbum.For( d, Random.Shared ) ) ];
		Viewer = new( [ .. thisYear.Concat( lastYear ).Where( d => d.Photos.Count > 0 ).Select( d => d.Gallery ) ] );
	}
}
