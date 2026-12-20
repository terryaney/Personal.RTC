using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Shared;
using static Rtc.Web.Pages.Admin.Forms.FormValues;

namespace Rtc.Web.Pages.Admin.Membership;

public sealed class IndexModel( RtcDbContext db ) : PageModel
{
	public const string Title = "Membership";

	/// <param name="UsedIn">The page texts and code that use the due's values.</param>
	public sealed record DueRow( int Id, string Label, string Price, int MemberCount, int NeedsPrimaryCount, IReadOnlyList<DataValues.UseLocation> UsedIn );

	public sealed class MembershipInput
	{
		private const string Money = "Enter an amount from $0 to $10,000, or leave it blank.";

		[Range( 0, 10000 ), Rule( Money ), Display( Name = "Processing Fee" )]
		public decimal? ProcessingFee { get; set; }

		[Range( 0, 10000 ), Rule( Money ), Display( Name = "Cancellation Fee" )]
		public decimal? CancelFee { get; set; }

		[Range( 0, 100 ), Rule( "Enter a percent from 0 to 100, or leave it blank." ), Display( Name = "Prepay Discount" )]
		public decimal? PrepayDiscountPercent { get; set; }

		[Range( 0, 10000 ), Rule( Money ), Display( Name = "Guest Fee" )]
		public decimal? GuestFee { get; set; }
	}

	[BindProperty]
	public MembershipInput Input { get; set; } = new();

	public string SiteCode { get; private set; } = "";

	public IReadOnlyList<DueRow> Dues { get; private set; } = [];
	public bool ShowMemberCounts => PresentationSettings.FullMembership( HttpContext );

	public DataKeyUsage Usage { get; private set; } = new( Title, [] );

	private IReadOnlyList<DataValues.Use> uses = [];

	/// <param name="field">The site value's last name part, e.g. "guest-fee".</param>
	public UsageChip FieldUsage( string field ) => UsageChip.Value( field, uses, [ $"{SiteCode}.site.{field}" ] );

	/// <summary>Only Indoor charges processing and cancellation fees and offers a prepay discount; Outdoor has just its guest fee.</summary>
	public bool HasMembershipFees => SiteCode == AdminSite.Indoor;

	public SitePreview SitePreview => new( "Membership Dues Preview", Url.Page( null, "SitePreview", new { site = SiteCode } )!, Post: true );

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

		if ( !SaveChanges.Any( db ) )
		{
			TempData[ "Message" ] = SaveChanges.NothingChanged;
			return RedirectToPage();
		}

		await db.SaveChangesAsync();

		TempData[ "Message" ] = $"Saved the {site.Name} membership.";

		return RedirectToPage();
	}

	public async Task<IActionResult> OnPostSortAsync( [FromBody] int[] ids )
	{
		var code = AdminSite.FromRoute( HttpContext );
		var dues = await db.MembershipDues.Where( d => d.Site.Code == code ).ToListAsync();

		if ( !RowOrder.Apply( dues, ids, d => d.Id, ( d, sort ) => d.Sort = sort ) )
		{
			TempData[ "Error" ] = RowOrder.StaleMessage;
			return new ConflictResult();
		}

		await db.SaveChangesAsync();

		return new NoContentResult();
	}

	public async Task<IActionResult> OnPostSitePreviewAsync()
	{
		if ( !ModelState.IsValid ) return SitePreviewDocument.Nothing( this, "Enter valid fee amounts to see the membership preview." );

		var code = AdminSite.FromRoute( HttpContext );
		var site = await db.Sites.AsNoTracking().SingleAsync( s => s.Code == code );
		var dues = await db.MembershipDues.AsNoTracking().Where( d => d.SiteId == site.Id ).OrderBy( d => d.Sort ).ThenBy( d => d.Id ).ToListAsync();
		var indoor = code == AdminSite.Indoor;

		if ( indoor )
		{
			site.MembershipProcessingFeeCents = Cents( Input.ProcessingFee );
			site.MembershipCancelFeeCents = Cents( Input.CancelFee );
			site.PrepayDiscountPercent = Input.PrepayDiscountPercent;
		}

		return SitePreviewDocument.Result( this, "Public/_MembershipDues", ( Rtc.Web.Pages.Sites.Dues.For( site, dues ), indoor ) );
	}

	public async Task<IActionResult> OnPostDeleteAsync( int id )
	{
		var code = AdminSite.FromRoute( HttpContext );
		var due = await db.MembershipDues.SingleOrDefaultAsync( d => d.Id == id && d.Site.Code == code );

		if ( due is null ) return NotFound();

		await using var opened = db.DraftSite is null ? null : db.OpenLive();

		if ( await ( opened ?? db ).Memberships.AnyAsync( m => m.MembershipDueId == id ) )
		{
			TempData[ "Error" ] = $"You cannot delete '{due.Label}' membership due because it is in use. To delete it, first move its members to another membership due, then try again.";
			return RedirectToPage();
		}

		db.MembershipDues.Remove( due );
		await db.SaveChangesAsync();

		TempData[ "Message" ] = $"Deleted {due.Label}.";

		return RedirectToPage();
	}

	private async Task<Site> LoadAsync()
	{
		var code = AdminSite.FromRoute( HttpContext );
		var site = await db.Sites.SingleAsync( s => s.Code == code );
		SiteCode = site.Code;

		var dues = await db.MembershipDues.AsNoTracking()
			.Where( d => d.SiteId == site.Id )
			.OrderBy( d => d.Sort ).ThenBy( d => d.Id )
			.ToListAsync();
		await using var live = db.DraftSite is null ? null : db.OpenLive();
		var counts = await ( live ?? db ).Memberships.AsNoTracking()
			.Where( m => m.SiteId == site.Id && m.Member.MergedIntoMemberId == null )
			.GroupBy( m => m.MembershipDueId )
			.Select( g => new
			{
				Id = g.Key,
				Members = g.Count( m => !m.MembershipDue.CoversHousehold || m.IsPrimary ),
				NeedsPrimary = g.Count( m => m.MembershipDue.CoversHousehold && !m.IsPrimary && m.PrimaryMemberId == null )
			} )
			.ToDictionaryAsync( c => c.Id );
		uses = await DataValues.LoadUsesAsync( db );

		Dues =
		[
			.. dues.Select( d => new DueRow(
				d.Id, d.Label, $"{Money( d.PriceCents )} per {d.Period.ToString().ToLowerInvariant()}",
				counts.GetValueOrDefault( d.Id )?.Members ?? 0, counts.GetValueOrDefault( d.Id )?.NeedsPrimary ?? 0,
				DataValues.UsedUnder( uses, d.Key is null ? null : $"{site.Code}.dues.{d.Key}." )
			) )
		];

		Usage = await DataKeyUsage.LoadAsync( db, uses, Title,
			[
				$"{site.Code}.site.processing-fee", $"{site.Code}.site.cancel-fee", $"{site.Code}.site.prepay-discount",
				$"{site.Code}.site.guest-fee", $"{site.Code}.dues."
			],
			Request.PathBase
		);

		return site;
	}

	private static string Money( int cents ) => ( cents / 100m ).ToString( "C", CultureInfo.GetCultureInfo( "en-US" ) );
}
