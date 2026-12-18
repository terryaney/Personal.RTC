using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Shared;
using Rtc.Web.Pages.Sites;
using Rtc.Web.Pages.Admin.Forms;
using static Rtc.Web.Pages.Admin.Forms.FormValues;

namespace Rtc.Web.Pages.Admin.BookingDetails;

public sealed class RateModel( RtcDbContext db ) : PageModel
{
	public sealed record PreviewRequest( string? Text );

	public sealed class WindowInput
	{
		public const string DaysRule = "Pick at least one day.";
		public const string UntilRule = "Enter a time after From.";

		[Rule( DaysRule ), SummaryLabel( "When: Days" )]
		public List<DayOfWeek> Days { get; set; } = [];

		[Rule( "Enter a time." ), SummaryLabel( "When: From" )]
		public TimeOnly? From { get; set; }

		[Rule( UntilRule ), SummaryLabel( "When: Until" )]
		public TimeOnly? Until { get; set; }
	}

	public sealed class RateInput
	{
		private const string Money = "Enter an amount from $0 to $10,000, or leave it blank.";
		private const string Date = "Enter a date, or leave it blank.";
		public const string NameRule = "Enter 1 to 100 characters, not used by another rate here.";
		public const string KeyRule = "Use lowercase letters, numbers and dashes (like family-day), not used by another rate here, or leave it blank. A key that's in use can't change.";
		public const string UntilRule = "Enter a date on or after From, or leave it blank.";

		[Required, StringLength( 100 ), Rule( NameRule )]
		public string Name { get; set; } = "";

		[StringLength( 50 ), RegularExpression( "^[a-z0-9]+(-[a-z0-9]+)*$" ), Rule( KeyRule ), Display( Name = "Data Value Key" )]
		public string? Key { get; set; }

		[StringLength( 10000 ), Rule( StaffText.Rule )]
		public string? Description { get; set; }

		[Range( 0, 10000 ), Rule( Money ), Display( Name = "Per Hour" )]
		public decimal? Hourly { get; set; }

		[Range( 0, 10000 ), Rule( Money ), Display( Name = "Purchase Price" )]
		public decimal? Purchase { get; set; }

		[StringLength( 50 ), Rule( "Use 50 characters or fewer." ), Display( Name = "Price Note" )]
		public string? PriceNote { get; set; }

		[Display( Name = "When" )]
		public List<WindowInput> Windows { get; set; } = [];

		[Rule( Date ), Display( Name = "From" ), SummaryLabel( "Availability: From" )]
		public DateOnly? AvailableFrom { get; set; }

		[Rule( UntilRule ), Display( Name = "Until" ), SummaryLabel( "Availability: Until" )]
		public DateOnly? AvailableUntil { get; set; }
	}

	[BindProperty( SupportsGet = true )]
	public int? Id { get; set; }

	[BindProperty]
	public RateInput Input { get; set; } = new();

	public string SiteCode { get; private set; } = "";

	public CourtRateKind Kind { get; private set; } = CourtRateKind.Promotion;

	/// <summary>The page texts and code that use the rate's saved key; while there are any, the key can't change.</summary>
	public IReadOnlyList<DataValues.UseLocation> KeyUsedIn { get; private set; } = [];

	/// <summary>The side panel's Usage pane: every location using the row's key or values; null for a new row.</summary>
	public DataKeyUsage? PanelUsage { get; private set; }

	public IReadOnlyList<DataValues.Value> Values { get; private set; } = [];

	public StaffText.Result DescriptionPreview { get; private set; } = new( "", [] );

	public string PreviewUrl => Url.Page( "/Admin/BookingDetails/Rate", "Preview", new { site = SiteCode } )!;

	private IReadOnlyList<DataValues.Use> uses = [];
	private string? valuePrefix;

	/// <param name="fields">The value's last name parts, e.g. "hourly".</param>
	public UsageChip Usage( params string[] fields ) => UsageChip.Value( fields[ 0 ], uses, valuePrefix is null ? [] : [ .. fields.Select( f => valuePrefix + f ) ] );

	public bool HasHourly => Kind is not ( CourtRateKind.NoCharge or CourtRateKind.Custom );

	public bool HasWindows => Kind is CourtRateKind.Standard or CourtRateKind.Prime or CourtRateKind.Promotion;

	public bool IsPromotion => Kind == CourtRateKind.Promotion;

	/// <summary>A promotion's offer dates, or the PCT season.</summary>
	public bool HasAvailability => Kind is CourtRateKind.Promotion or CourtRateKind.Pct;

	public const string EditHeading = "Edit Rate";

	public string Heading => Id is null ? "Add Rate" : EditHeading;

	public string CrumbTitle => string.IsNullOrWhiteSpace( Input.Name ) ? Heading : Input.Name.Trim();

	public async Task<IActionResult> OnGetAsync()
	{
		if ( await LoadAsync() is not { } rate ) return Id is null ? Page() : NotFound();

		Input = new RateInput
		{
			Name = rate.Name,
			Key = rate.Key,
			Description = rate.Description,
			Hourly = Dollars( rate.HourlyCents ),
			Purchase = Dollars( rate.PurchaseCents ),
			PriceNote = rate.PriceNote,
			Windows = [ .. rate.Windows.Select( w => new WindowInput { Days = DaysOf( w.Days ), From = w.From, Until = w.Until } ) ],
			AvailableFrom = rate.AvailableFrom,
			AvailableUntil = rate.AvailableUntil
		};
		DescriptionPreview = Render( Text( Input.Description ) );

		return Page();
	}

	public async Task<IActionResult> OnPostAsync()
	{
		var rate = await LoadAsync();

		if ( Id is not null && rate is null ) return NotFound();

		var siteId = await db.Sites.Where( s => s.Code == SiteCode ).Select( s => s.Id ).SingleAsync();
		var name = Input.Name?.Trim() ?? "";
		var key = Text( Input.Key );
		var others = db.CourtRates.Where( r => r.SiteId == siteId && !r.IsDeleted && r.Id != Id );

		if ( name.Length > 0 && await others.AnyAsync( r => r.Name == name ) )
		{
			ModelState.AddModelError( $"{nameof( Input )}.{nameof( Input.Name )}", RateInput.NameRule );
		}

		if ( key is not null && await others.AnyAsync( r => r.Key == key ) || rate is not null && KeyUsedIn.Count > 0 && key != rate.Key )
		{
			ModelState.AddModelError( $"{nameof( Input )}.{nameof( Input.Key )}", RateInput.KeyRule );
		}

		DescriptionPreview = Render( Text( Input.Description ) );

		if ( DescriptionPreview.Blocks )
		{
			ModelState.AddModelError( $"{nameof( Input )}.{nameof( Input.Description )}", StaffText.Rule );
		}

		if ( HasAvailability && Input.AvailableFrom > Input.AvailableUntil )
		{
			ModelState.AddModelError( $"{nameof( Input )}.{nameof( Input.AvailableUntil )}", RateInput.UntilRule );
		}

		if ( HasWindows )
		{
			for ( var i = 0; i < Input.Windows.Count; i++ )
			{
				var window = Input.Windows[ i ];
				var prefix = $"{nameof( Input )}.{nameof( Input.Windows )}[{i}]";

				if ( window.Days.Count == 0 )
				{
					ModelState.AddModelError( $"{prefix}.{nameof( WindowInput.Days )}", WindowInput.DaysRule );
				}

				if ( window.From is { } from && window.Until is { } until && until <= from )
				{
					ModelState.AddModelError( $"{prefix}.{nameof( WindowInput.Until )}", WindowInput.UntilRule );
				}

				if ( window.From is null )
				{
					ModelState.AddModelError( $"{prefix}.{nameof( WindowInput.From )}", "Enter a time." );
				}

				if ( window.Until is null )
				{
					ModelState.AddModelError( $"{prefix}.{nameof( WindowInput.Until )}", WindowInput.UntilRule );
				}
			}
		}

		if ( !ModelState.IsValid ) return Page();

		var adding = rate is null;

		if ( rate is null )
		{
			var lastSort = await db.CourtRates.Where( r => r.SiteId == siteId ).MaxAsync( r => (int?)r.Sort ) ?? 0;
			rate = new CourtRate { SiteId = siteId, Kind = CourtRateKind.Promotion, Name = "", Sort = lastSort + 1 };
			db.CourtRates.Add( rate );
		}

		Apply( rate, Input.Windows );

		if ( adding )
		{
			await db.SaveChangesAsync();
		}
		else if ( !SaveChanges.Any( db ) )
		{
			TempData[ "Message" ] = SaveChanges.NothingChanged;
			return RedirectToPage( "/Admin/BookingDetails/Index", new { site = SiteCode } );
		}

		await db.SaveChangesAsync();

		TempData[ "Message" ] = adding ? $"Added {rate.Name}." : $"Saved {rate.Name}.";

		return RedirectToPage( "/Admin/BookingDetails/Index", new { site = SiteCode } );
	}

	public async Task<IActionResult> OnPostPreviewAsync( [FromBody] PreviewRequest request )
	{
		Values = await DataValues.LoadAsync( db );
		var result = Render( request.Text );

		return new JsonResult( new { html = result.Html, problems = result.Problems.Select( p => new { message = p.Message, blocks = p.Blocks } ) } );
	}

	public SitePreview SitePreview => new( "Court Time & Fees Preview", ( Id is null ? Url.Page( "/Admin/BookingDetails/Rate", "SitePreview", new { site = SiteCode } ) : Url.Page( "/Admin/BookingDetails/Rate", "SitePreview", new { site = SiteCode, id = Id } ) )!, Post: true, "How Court Time & Fees shows on the site page with this rate as the form now reads." );

	/// <summary>The site page's Court Time &amp; Fees with this rate as the form now reads; nothing is saved.</summary>
	public async Task<IActionResult> OnPostSitePreviewAsync( [FromServices] SiteValuesCache valuesCache, [FromServices] TimeProvider time )
	{
		if ( await LoadAsync() is null && Id is not null ) return NotFound();

		var section = await CourtFees.PreviewAsync( db, valuesCache, SiteCode, Request.PathBase, ClubTime.Today( time ), ( site, rates ) =>
		{
			var rate = rates.SingleOrDefault( r => r.Id == Id );

			if ( rate is null )
			{
				rate = new CourtRate { SiteId = site.Id, Kind = CourtRateKind.Promotion, Name = "" };
				rates.Add( rate );
			}

			Apply( rate, Input.Windows.Where( w => w.From is not null && w.Until > w.From ) );
		} );

		return SitePreviewDocument.Result( this, "Public/_CourtFees", section );
	}

	/// <param name="windows">Each complete, with From and Until.</param>
	private void Apply( CourtRate rate, IEnumerable<WindowInput> windows )
	{
		rate.Name = Input.Name?.Trim() ?? "";
		rate.Key = Text( Input.Key );
		rate.Description = Text( Input.Description );

		if ( HasHourly )
		{
			rate.HourlyCents = Cents( Input.Hourly );
		}

		if ( HasWindows )
		{
			rate.Windows = [ .. windows.Select( w => new RateWindow( FlagsOf( w.Days ), w.From!.Value, w.Until!.Value ) ) ];
		}

		if ( IsPromotion )
		{
			rate.PurchaseCents = Cents( Input.Purchase );
			rate.PriceNote = Text( Input.PriceNote );
		}

		if ( HasAvailability )
		{
			rate.AvailableFrom = Input.AvailableFrom;
			rate.AvailableUntil = Input.AvailableUntil;
		}
	}

	private StaffText.Result Render( string? text ) =>
		StaffText.Render( text, DataValues.ByName( Values ), preview: true, Request.PathBase );

	private async Task<CourtRate?> LoadAsync()
	{
		SiteCode = AdminSite.FromRoute( HttpContext )!;
		Values = await DataValues.LoadAsync( db );

		if ( Id is null ) return null;

		var rate = await db.CourtRates.SingleOrDefaultAsync( r => r.Id == Id && r.Site.Code == SiteCode && !r.IsDeleted );
		Kind = rate?.Kind ?? CourtRateKind.Promotion;

		if ( rate is null ) return null;

		uses = await DataValues.LoadUsesAsync( db );
		valuePrefix = await DataValues.PrefixAsync( db, rate );
		KeyUsedIn = DataValues.UsedUnder( uses, valuePrefix );
		PanelUsage = valuePrefix is null ? null : await DataKeyUsage.LoadAsync( db, uses, rate.Name, [ valuePrefix ], Request.PathBase );

		return rate;
	}

	private static List<DayOfWeek> DaysOf( RateDays days ) =>
		[ .. Enum.GetValues<DayOfWeek>().Where( d => days.HasFlag( FlagOf( d ) ) ).OrderBy( d => ( (int)d + 6 ) % 7 ) ];

	private static RateDays FlagsOf( IEnumerable<DayOfWeek> days ) => days.Aggregate( RateDays.None, ( all, d ) => all | FlagOf( d ) );

	private static RateDays FlagOf( DayOfWeek day ) => (RateDays)( 1 << ( ( (int)day + 6 ) % 7 ) );
}
