using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Rtc.Web.Pages.Courts;

/// <summary>The Court display for a monitor at the desk (RTC-04): no sign-in, since it shows only what Court Availability's public view may.</summary>
public sealed class DisplayModel( RtcDbContext db, TimeProvider time ) : PageModel
{
	public CourtDisplay.View View { get; private set; } = null!;

	/// <param name="date">"yyyy-MM-dd": Bookings staff only, the day to show instead of today.</param>
	/// <param name="at">"16:30": Bookings staff only, the time to show instead of now; the board counts on from it.</param>
	public async Task<IActionResult> OnGetAsync( string site, string? date, string? at )
	{
		if ( await LoadAsync( site, date, at ) is not { } view ) return NotFound();

		View = view;
		return Page();
	}

	/// <summary>The page's 2-minute refresh: the same view, now (or at the preview's time, which the script sends on).</summary>
	public async Task<IActionResult> OnGetRefreshAsync( string site, string? date, string? at ) =>
		await LoadAsync( site, date, at ) is { } view ? new JsonResult( view ) : NotFound();

	private async Task<CourtDisplay.View?> LoadAsync( string site, string? date, string? at )
	{
		var now = ClubTime.Now( time );
		if ( !User.MakesBookings() || ( date is null && at is null ) ) return await CourtDisplay.LoadAsync( db, site, now );

		var day = DateOnly.TryParseExact( date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var picked ) ? picked : DateOnly.FromDateTime( now );
		var clock = TimeOnly.TryParseExact( at, [ "H:mm", "HH:mm" ], CultureInfo.InvariantCulture, DateTimeStyles.None, out var shown ) ? shown : TimeOnly.FromDateTime( now );

		return await CourtDisplay.LoadAsync( db, site, day.ToDateTime( clock ) ) is { } view ? view with { Preview = true } : null;
	}
}
