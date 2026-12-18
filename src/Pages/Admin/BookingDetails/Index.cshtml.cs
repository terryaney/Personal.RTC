using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Shared;
using Rtc.Web.Pages.Sites;

namespace Rtc.Web.Pages.Admin.BookingDetails;

public sealed class IndexModel( RtcDbContext db, TimeProvider time, SiteValuesCache valuesCache ) : PageModel
{
	public const string Title = "Booking Details";

	/// <param name="UsedIn">The page texts and code that use the rate's values.</param>
	public sealed record RateRow( int Id, string Name, bool BuiltIn, string PerHour, string? Purchase, string Availability, IReadOnlyList<DataValues.UseLocation> UsedIn );

	public sealed class SettingsInput
	{
		[Range( 1, 60 ), Rule( "Enter a whole number from 1 to 60." ), Display( Name = "Public Booking Window" )]
		public int BookingWindowDays { get; set; }

		[Range( 0, 10000 ), Rule( "Enter an amount from $0 to $10,000, or leave it blank." ), Display( Name = "Ball Machine Fee" )]
		public decimal? BallMachineFee { get; set; }

		[Range( 1, 20 ), Rule( "Enter a whole number from 1 to 20." ), Display( Name = "Max Active Public Bookings" )]
		public int MaxActivePublicBookings { get; set; }
	}

	[BindProperty]
	public SettingsInput Input { get; set; } = new();

	public string SiteCode { get; private set; } = "";

	public IReadOnlyList<RateRow> Rates { get; private set; } = [];

	public DataKeyUsage Usage { get; private set; } = new( Title, [] );

	private IReadOnlyList<DataValues.Use> uses = [];

	/// <param name="field">The site value's last name part, e.g. "ball-machine-fee".</param>
	public UsageChip FieldUsage( string field ) => UsageChip.Value( field, uses, [ $"{SiteCode}.site.{field}" ] );

	public async Task OnGetAsync()
	{
		var site = await LoadAsync();
		Input = new SettingsInput { BookingWindowDays = site.BookingWindowDays, BallMachineFee = FormValues.Dollars( site.BallMachineFeeCents ), MaxActivePublicBookings = site.MaxActivePublicBookings };
	}

	public async Task<IActionResult> OnPostAsync()
	{
		var site = await LoadAsync();

		if ( !ModelState.IsValid ) return Page();

		site.BookingWindowDays = Input.BookingWindowDays;
		site.BallMachineFeeCents = FormValues.Cents( Input.BallMachineFee );
		site.MaxActivePublicBookings = Input.MaxActivePublicBookings;

		if ( !SaveChanges.Any( db ) )
		{
			TempData[ "Message" ] = SaveChanges.NothingChanged;
			return RedirectToPage();
		}

		await db.SaveChangesAsync();

		TempData[ "Message" ] = $"Saved the {site.Name} booking details.";

		return RedirectToPage();
	}

	public SitePreview SitePreview => new( "Court Time & Fees Preview", Url.Page( "/Admin/BookingDetails/Index", "SitePreview", new { site = SiteCode } )!, Post: true, "How Court Time & Fees shows on the site page." );

	/// <summary>The site page's Court Time &amp; Fees with the Ball Machine Fee as the form now reads; nothing is saved.</summary>
	public async Task<IActionResult> OnPostSitePreviewAsync()
	{
		var section = await CourtFees.PreviewAsync( db, valuesCache, AdminSite.FromRoute( HttpContext )!, Request.PathBase, ClubTime.Today( time ),
			( site, _ ) => site.BallMachineFeeCents = FormValues.Cents( Input.BallMachineFee ) );

		return SitePreviewDocument.Result( this, "Public/_CourtFees", section );
	}

	public async Task<IActionResult> OnPostSortAsync( [FromBody] int[] ids )
	{
		var code = AdminSite.FromRoute( HttpContext );
		var rates = await db.CourtRates.Where( r => r.Site.Code == code && !r.IsDeleted ).ToListAsync();

		if ( !RowOrder.Apply( rates, ids, r => r.Id, ( r, sort ) => r.Sort = sort ) )
		{
			TempData[ "Error" ] = RowOrder.StaleMessage;
			return new ConflictResult();
		}

		await db.SaveChangesAsync();

		return new NoContentResult();
	}

	public async Task<IActionResult> OnPostDeleteAsync( int id )
	{
		var code = AdminSite.FromRoute( HttpContext );
		var rate = await db.CourtRates.SingleOrDefaultAsync( r => r.Id == id && r.Site.Code == code && !r.IsDeleted && r.Kind == CourtRateKind.Promotion );

		if ( rate is null ) return NotFound();

		rate.IsDeleted = true;
		await db.SaveChangesAsync();

		TempData[ "Message" ] = $"Deleted {rate.Name}.";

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
		uses = await DataValues.LoadUsesAsync( db );

		Rates =
		[
			.. rates.Select( r => new RateRow(
				r.Id,
				r.Name,
				r.Kind != CourtRateKind.Promotion,
				r.Kind == CourtRateKind.Custom ? "Set on each booking" : r.HourlyCents is { } hourly ? $"{Money( hourly )}/hr" : "Not set",
				Purchase( r ),
				Availability( r, today ),
				DataValues.UsedUnder( uses, r.Key is null ? null : $"{site.Code}.rates.{r.Key}." )
			) )
		];

		Usage = await DataKeyUsage.LoadAsync( db, uses, Title,
			[ $"{site.Code}.site.booking-window", $"{site.Code}.site.ball-machine-fee", $"{site.Code}.site.max-active-bookings", $"{site.Code}.rates." ],
			Request.PathBase
		);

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
