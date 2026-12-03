using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Admin.History;
using static Rtc.Web.Pages.Admin.Forms.FormValues;

namespace Rtc.Web.Pages.Admin.Membership;

public sealed class DueModel( RtcDbContext db, TimeProvider time ) : PageModel
{
	[EditsTable( nameof( MembershipDue ) )]
	public sealed class DueInput
	{
		public const string LabelRule = "Enter 1 to 100 characters, not used by another due here.";
		public const string KeyRule = "Use lowercase letters, numbers and dashes (like junior), not used by another due here, or leave it blank. A key that's in use can't change.";

		[Required, StringLength( 100 ), Rule( LabelRule ), Display( Name = "Membership" )]
		public string Label { get; set; } = "";

		[StringLength( 50 ), RegularExpression( "^[a-z0-9]+(-[a-z0-9]+)*$" ), Rule( KeyRule ), Display( Name = "Data Value Key" )]
		public string? Key { get; set; }

		[Required, Range( 0, 10000 ), Rule( "Enter an amount from $0 to $10,000." ), Display( Name = "Price" ), EditsColumn( nameof( MembershipDue.PriceCents ) )]
		public decimal? Price { get; set; }

		[Required, Rule( "Pick per month or per season." ), Display( Name = "Charged" )]
		public MembershipPeriod? Period { get; set; }

		[Display( Name = "Covers a Household" )]
		public bool CoversHousehold { get; set; }
	}

	[BindProperty( SupportsGet = true )]
	public int? Id { get; set; }

	[BindProperty]
	public DueInput Input { get; set; } = new();

	public string SiteCode { get; private set; } = "";

	/// <summary>The page texts and code that use the due's saved key; while there are any, the key can't change.</summary>
	public IReadOnlyList<DataValues.UseLocation> KeyUsedIn { get; private set; } = [];

	/// <summary>The side panel's Usage pane: every location using the row's key or values; null for a new row.</summary>
	public DataKeyUsage? PanelUsage { get; private set; }

	private IReadOnlyList<DataValues.Use> uses = [];
	private string? valuePrefix;

	/// <param name="fields">The value's last name parts, e.g. "price".</param>
	public UsageChip Usage( params string[] fields ) => UsageChip.Value( fields[ 0 ], uses, valuePrefix is null ? [] : [ .. fields.Select( f => valuePrefix + f ) ] );

	public const string EditHeading = "Edit Membership Due";

	public string Heading => Id is null ? "Add Membership Due" : EditHeading;

	public string CrumbTitle => string.IsNullOrWhiteSpace( Input.Label ) ? Heading : Input.Label.Trim();

	public async Task<IActionResult> OnGetAsync()
	{
		if ( await LoadAsync() is not { } due ) return Id is null ? Page() : NotFound();

		Input = new DueInput
		{
			Label = due.Label,
			Key = due.Key,
			Price = Dollars( due.PriceCents ),
			Period = due.Period,
			CoversHousehold = due.CoversHousehold
		};

		return Page();
	}

	public async Task<IActionResult> OnPostAsync()
	{
		var due = await LoadAsync();

		if ( Id is not null && due is null ) return NotFound();

		var siteId = await db.Sites.Where( s => s.Code == SiteCode ).Select( s => s.Id ).SingleAsync();
		var label = Input.Label?.Trim() ?? "";
		var key = Text( Input.Key );
		var others = db.MembershipDues.Where( d => d.SiteId == siteId && !d.IsDeleted && d.Id != Id );

		if ( label.Length > 0 && await others.AnyAsync( d => d.Label == label ) )
		{
			ModelState.AddModelError( $"{nameof( Input )}.{nameof( Input.Label )}", DueInput.LabelRule );
		}

		if ( key is not null && await others.AnyAsync( d => d.Key == key ) || due is not null && KeyUsedIn.Count > 0 && key != due.Key )
		{
			ModelState.AddModelError( $"{nameof( Input )}.{nameof( Input.Key )}", DueInput.KeyRule );
		}

		if ( !ModelState.IsValid ) return Page();

		if ( due is not null && due.CoversHousehold && !Input.CoversHousehold )
		{
			await using var live = db.OpenLive();
			if ( await live.Memberships.AnyAsync( m => m.MembershipDueId == due.Id && ( m.IsPrimary || m.PrimaryMemberId != null ) ) )
			{
				ModelState.AddModelError( "Input.CoversHousehold", "Move the household members to another membership before turning this off." );
				return Page();
			}
		}

		var adding = due is null;

		if ( due is null )
		{
			var lastSort = await db.MembershipDues.Where( d => d.SiteId == siteId ).MaxAsync( d => (int?)d.Sort ) ?? 0;
			due = new MembershipDue { SiteId = siteId, Label = "", Sort = lastSort + 1 };
			db.MembershipDues.Add( due );
		}

		due.Label = label;
		due.Key = key;
		due.PriceCents = Cents( Input.Price )!.Value;
		due.Period = Input.Period!.Value;
		due.CoversHousehold = Input.CoversHousehold;

		var changedBy = User.FindFirstValue( ClaimTypes.Email )!;

		if ( adding )
		{
			await db.SaveChangesAsync();
			ContentHistoryWriter.AddCreated( db, due, IndexModel.Title, due.Label, changedBy, ClubTime.Now( time ) );
		}
		else if ( !ContentHistoryWriter.AddChanges( db, due, IndexModel.Title, due.Label, changedBy, ClubTime.Now( time ) ) )
		{
			TempData[ "Message" ] = ContentHistoryWriter.NothingChanged;
			return RedirectToPage( "/Admin/Membership/Index", new { site = SiteCode } );
		}

		await db.SaveChangesAsync();

		TempData[ "Message" ] = adding ? $"Added {due.Label}." : $"Saved {due.Label}.";

		return RedirectToPage( "/Admin/Membership/Index", new { site = SiteCode } );
	}

	private async Task<MembershipDue?> LoadAsync()
	{
		SiteCode = AdminSite.FromRoute( HttpContext )!;

		if ( Id is null ) return null;

		var due = await db.MembershipDues.SingleOrDefaultAsync( d => d.Id == Id && d.Site.Code == SiteCode && !d.IsDeleted );

		if ( due is null ) return null;

		uses = await DataValues.LoadUsesAsync( db );
		valuePrefix = await DataValues.PrefixAsync( db, due );
		KeyUsedIn = DataValues.UsedUnder( uses, valuePrefix );
		PanelUsage = valuePrefix is null ? null : await DataKeyUsage.LoadAsync( db, uses, due.Label, [ valuePrefix ], Request.PathBase );

		return due;
	}
}
