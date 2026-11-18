using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Data;
using Rtc.Web.Infrastructure;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Admin.History;

namespace Rtc.Web.Pages.Admin.CourtDetails;

public sealed class IndexModel( RtcDbContext db, TimeProvider time ) : PageModel
{
	public const string Title = "Court Details";

	public sealed record RateRow( int Id, string Name, bool BuiltIn, string PerHour, string? Purchase, string Availability );

	public sealed class SettingsInput
	{

		[Range( 1, 60 ), Rule( "Enter a whole number from 1 to 60." ), Display( Name = "Public Booking Window" )]
		public int BookingWindowDays { get; set; }
	}

	[BindProperty]
	public SettingsInput Input { get; set; } = new();

	public string SiteCode { get; private set; } = "";

	public IReadOnlyList<RateRow> Rates { get; private set; } = [];

	public async Task OnGetAsync()
	{
		var site = await LoadAsync();
		Input = new SettingsInput { BookingWindowDays = site.BookingWindowDays };
	}

	public async Task<IActionResult> OnPostAsync()
	{
		var site = await LoadAsync();
		if ( !ModelState.IsValid )
		{
			return Page();
		}

		site.BookingWindowDays = Input.BookingWindowDays;

		if ( !ContentHistoryWriter.AddChanges( db, site, Title, null, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ) ) )
		{
			TempData[ "Message" ] = "Nothing changed.";
			return RedirectToPage();
		}

		await db.SaveChangesAsync();

		TempData[ "Message" ] = $"Saved the {site.Name} court details.";
		return RedirectToPage();
	}

	public async Task<IActionResult> OnPostMoveAsync( int id, bool up )
	{
		var code = AdminSite.FromRoute( HttpContext );
		var rates = await db.CourtRates.Where( r => r.Site.Code == code && !r.IsDeleted ).OrderBy( r => r.Sort ).ThenBy( r => r.Id ).ToListAsync();
		var index = rates.FindIndex( r => r.Id == id );
		var other = index + ( up ? -1 : 1 );
		if ( index < 0 || other < 0 || other >= rates.Count )
		{
			return RedirectToPage();
		}

		( rates[ index ], rates[ other ] ) = ( rates[ other ], rates[ index ] );
		for ( var i = 0; i < rates.Count; i++ )
		{
			rates[ i ].Sort = i + 1;
		}
		await db.SaveChangesAsync();
		return RedirectToPage();
	}

	public async Task<IActionResult> OnPostDeleteAsync( int id )
	{
		var code = AdminSite.FromRoute( HttpContext );
		var rate = await db.CourtRates.SingleOrDefaultAsync( r => r.Id == id && r.Site.Code == code && !r.IsDeleted && r.Kind == CourtRateKind.Promotion );
		if ( rate is null )
		{
			return NotFound();
		}

		rate.IsDeleted = true;
		ContentHistoryWriter.AddChanges( db, rate, Title, rate.Name, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ), HistoryAction.Deleted );
		await db.SaveChangesAsync();

		TempData[ "Message" ] = $"Deleted {rate.Name}. View History can restore it.";
		return RedirectToPage();
	}

	private async Task<Site> LoadAsync()
	{
		var code = AdminSite.FromRoute( HttpContext );
		var site = await db.Sites.SingleAsync( s => s.Code == code );
		SiteCode = site.Code;

		var today = ClubTime.Today( time );
		var rates = await db.CourtRates.AsNoTracking()
			.Where( r => r.SiteId == site.Id && !r.IsDeleted )
			.OrderBy( r => r.Sort ).ThenBy( r => r.Id )
			.ToListAsync();
		Rates = [ .. rates.Select( r => new RateRow(
			r.Id,
			r.Name,
			r.Kind != CourtRateKind.Promotion,
			r.Kind == CourtRateKind.Custom ? "Set on each booking" : r.HourlyCents is { } hourly ? $"{Money( hourly )}/hr" : "Not set",
			Purchase( r ),
			Availability( r, today ) ) ) ];
		return site;
	}

	private static string? Purchase( CourtRate rate ) =>
		rate.PurchaseCents is { } cents ? $"{Money( cents )} {rate.PriceNote}".TrimEnd() : null;

	private static string Availability( CourtRate rate, DateOnly today ) =>
		rate.Kind is not ( CourtRateKind.Promotion or CourtRateKind.Pct ) ? "Always"
		: rate.AvailableFrom > today ? $"From {rate.AvailableFrom:MMM d, yyyy}"
		: rate.AvailableUntil < today ? "Expired"
		: rate.AvailableUntil is { } until ? $"Until {until:MMM d, yyyy}"
		: "Always";

	private static string Money( int cents ) => ( cents / 100m ).ToString( "C", CultureInfo.GetCultureInfo( "en-US" ) );
}
