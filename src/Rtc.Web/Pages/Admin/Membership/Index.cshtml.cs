using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Data;
using Rtc.Web.Infrastructure;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Admin.History;
using static Rtc.Web.Pages.Admin.Forms.FormValues;

namespace Rtc.Web.Pages.Admin.Membership;

public sealed class IndexModel( RtcDbContext db, TimeProvider time ) : PageModel
{
	public const string Title = "Membership";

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
		if ( !ModelState.IsValid )
		{
			return Page();
		}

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

	private async Task<Site> LoadAsync()
	{
		var code = AdminSite.FromRoute( HttpContext );
		var site = await db.Sites.SingleAsync( s => s.Code == code );
		SiteCode = site.Code;
		return site;
	}
}
