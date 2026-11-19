using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Admin.History;
using static Rtc.Web.Pages.Admin.Forms.FormValues;

namespace Rtc.Web.Pages.Admin.Membership;

public sealed class IndexModel( RtcDbContext db, TimeProvider time ) : PageModel
{
	public const string Title = "Membership";

	public sealed record DueRow( int Id, string Label, string Price );

	[EditsTable( nameof( Site ) )]
	public sealed class MembershipInput
	{
		private const string Money = "Enter an amount from $0 to $10,000, or leave it blank.";

		[Range( 0, 10000 ), Rule( Money ), Display( Name = "Processing Fee" ), EditsColumn( nameof( Site.MembershipProcessingFeeCents ) )]
		public decimal? ProcessingFee { get; set; }

		[Range( 0, 10000 ), Rule( Money ), Display( Name = "Cancellation Fee" ), EditsColumn( nameof( Site.MembershipCancelFeeCents ) )]
		public decimal? CancelFee { get; set; }

		[Range( 0, 100 ), Rule( "Enter a percent from 0 to 100, or leave it blank." ), Display( Name = "Prepay Discount" )]
		public decimal? PrepayDiscountPercent { get; set; }

		[Range( 0, 10000 ), Rule( Money ), Display( Name = "Guest Fee" ), EditsColumn( nameof( Site.GuestFeeCents ) )]
		public decimal? GuestFee { get; set; }
	}

	[BindProperty]
	public MembershipInput Input { get; set; } = new();

	public string SiteCode { get; private set; } = "";

	public IReadOnlyList<DueRow> Dues { get; private set; } = [];

	/// <summary>Only Indoor charges processing and cancellation fees and offers a prepay discount; Outdoor has just its guest fee.</summary>
	public bool HasMembershipFees => SiteCode == AdminSite.Indoor;

	public async Task OnGetAsync()
	{
		var site = await LoadAsync();
		Input = new MembershipInput
		{
			ProcessingFee = Dollars( site.MembershipProcessingFeeCents ),
			CancelFee = Dollars( site.MembershipCancelFeeCents ),
			PrepayDiscountPercent = site.PrepayDiscountPercent,
			GuestFee = Dollars( site.GuestFeeCents )
		};
	}

	public async Task<IActionResult> OnPostAsync()
	{
		var site = await LoadAsync();

		if ( !HasMembershipFees )
		{
			foreach ( var field in new[] { nameof( Input.ProcessingFee ), nameof( Input.CancelFee ), nameof( Input.PrepayDiscountPercent ) } )
			{
				ModelState.Remove( $"{nameof( Input )}.{field}" );
			}
		}

		if ( !ModelState.IsValid ) return Page();

		if ( HasMembershipFees )
		{
			site.MembershipProcessingFeeCents = Cents( Input.ProcessingFee );
			site.MembershipCancelFeeCents = Cents( Input.CancelFee );
			site.PrepayDiscountPercent = Input.PrepayDiscountPercent;
		}

		site.GuestFeeCents = Cents( Input.GuestFee );

		if ( !ContentHistoryWriter.AddChanges( db, site, Title, null, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ) ) )
		{
			TempData[ "Message" ] = "Nothing changed.";
			return RedirectToPage();
		}

		await db.SaveChangesAsync();

		TempData[ "Message" ] = $"Saved the {site.Name} membership.";

		return RedirectToPage();
	}

	public async Task<IActionResult> OnPostMoveAsync( int id, bool up )
	{
		var code = AdminSite.FromRoute( HttpContext );
		var dues = await db.MembershipDues.Where( d => d.Site.Code == code && !d.IsDeleted ).OrderBy( d => d.Sort ).ThenBy( d => d.Id ).ToListAsync();
		var index = dues.FindIndex( d => d.Id == id );
		var other = index + ( up ? -1 : 1 );

		if ( index < 0 || other < 0 || other >= dues.Count ) return RedirectToPage();

		( dues[ index ], dues[ other ] ) = ( dues[ other ], dues[ index ] );

		for ( var i = 0; i < dues.Count; i++ )
		{
			dues[ i ].Sort = i + 1;
		}

		await db.SaveChangesAsync();

		return RedirectToPage();
	}

	public async Task<IActionResult> OnPostDeleteAsync( int id )
	{
		var code = AdminSite.FromRoute( HttpContext );
		var due = await db.MembershipDues.SingleOrDefaultAsync( d => d.Id == id && d.Site.Code == code && !d.IsDeleted );

		if ( due is null ) return NotFound();

		due.IsDeleted = true;
		ContentHistoryWriter.AddChanges( db, due, Title, due.Label, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ), HistoryAction.Deleted );
		await db.SaveChangesAsync();

		TempData[ "Message" ] = $"Deleted {due.Label}. View History can restore it.";

		return RedirectToPage();
	}

	private async Task<Site> LoadAsync()
	{
		var code = AdminSite.FromRoute( HttpContext );
		var site = await db.Sites.SingleAsync( s => s.Code == code );
		SiteCode = site.Code;

		var dues = await db.MembershipDues.AsNoTracking()
			.Where( d => d.SiteId == site.Id && !d.IsDeleted )
			.OrderBy( d => d.Sort ).ThenBy( d => d.Id )
			.ToListAsync();

		Dues = [ .. dues.Select( d => new DueRow( d.Id, d.Label, $"{Money( d.PriceCents )} per {d.Period.ToString().ToLowerInvariant()}" ) ) ];

		return site;
	}

	private static string Money( int cents ) => ( cents / 100m ).ToString( "C", CultureInfo.GetCultureInfo( "en-US" ) );
}
