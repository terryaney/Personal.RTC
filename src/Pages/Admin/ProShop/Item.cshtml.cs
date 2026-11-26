using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Admin.History;
using static Rtc.Web.Pages.Admin.Forms.FormValues;

namespace Rtc.Web.Pages.Admin.ProShop;

public sealed class ItemModel( RtcDbContext db, TimeProvider time ) : PageModel
{
	[EditsTable( nameof( PriceItem ) )]
	public sealed class ItemInput
	{
		public const string LabelRule = "Enter 1 to 100 characters, not used by another item in this group.";
		public const string KeyRule = "Use lowercase letters, numbers and dashes (like head-fxp), not used by another item in this group, or leave it blank. A key that's in use can't change.";

		[Required, StringLength( 100 ), Rule( LabelRule ), Display( Name = "Item" )]
		public string Label { get; set; } = "";

		[StringLength( 50 ), RegularExpression( "^[a-z0-9]+(-[a-z0-9]+)*$" ), Rule( KeyRule ), Display( Name = "Data Value Key" )]
		public string? Key { get; set; }

		[Range( 0, 10000 ), Rule( "Enter an amount from $0 to $10,000, or leave it blank for a line with no price." ), Display( Name = "Price" ), EditsColumn( nameof( PriceItem.PriceCents ) )]
		public decimal? Price { get; set; }

		[StringLength( 200 ), Rule( "Enter up to 200 characters, or leave it blank." ), Display( Name = "Note" )]
		public string? Note { get; set; }
	}

	[BindProperty( SupportsGet = true )]
	public int GroupId { get; set; }

	[BindProperty( SupportsGet = true )]
	public int? Id { get; set; }

	[BindProperty]
	public ItemInput Input { get; set; } = new();

	public string SiteCode { get; private set; } = "";

	public string GroupName { get; private set; } = "";

	/// <summary>The group's built-in code; null for a shop group.</summary>
	public string? GroupCode { get; private set; }

	/// <summary>The page texts and code that use the item's saved key; while there are any, the key can't change.</summary>
	public IReadOnlyList<DataValues.UseLocation> KeyUsedIn { get; private set; } = [];

	/// <summary>The side panel's Usage pane: every location using the row's key or values; null for a new row.</summary>
	public DataKeyUsage? PanelUsage { get; private set; }

	private IReadOnlyList<DataValues.Use> uses = [];
	private string? valuePrefix;

	/// <param name="fields">The value's last name parts, e.g. "price".</param>
	public UsageChip Usage( params string[] fields ) => UsageChip.Value( fields[ 0 ], uses, valuePrefix is null ? [] : [ .. fields.Select( f => valuePrefix + f ) ] );

	public string Heading => Id is null ? $"Add {GroupName} Item" : EditHeadingFor( GroupName );

	public static string EditHeadingFor( string groupName ) => $"Edit {groupName} Item";

	public string CrumbTitle => string.IsNullOrWhiteSpace( Input.Label ) ? Heading : Input.Label.Trim();

	public async Task<IActionResult> OnGetAsync()
	{
		if ( await LoadAsync() is not { } loaded ) return NotFound();

		if ( loaded.Item is { } item )
		{
			Input = new ItemInput
			{
				Label = item.Label,
				Key = item.Key,
				Price = Dollars( item.PriceCents ),
				Note = item.Note
			};
		}

		return Page();
	}

	public async Task<IActionResult> OnPostAsync()
	{
		if ( await LoadAsync() is not ( var group, var item ) ) return NotFound();

		var label = Input.Label?.Trim() ?? "";
		var key = Text( Input.Key );
		var others = db.PriceItems.Where( i => i.PriceGroupId == group.Id && !i.IsDeleted && i.Id != Id );

		if ( label.Length > 0 && await others.AnyAsync( i => i.Label == label ) )
		{
			ModelState.AddModelError( $"{nameof( Input )}.{nameof( Input.Label )}", ItemInput.LabelRule );
		}

		if ( key is not null && await others.AnyAsync( i => i.Key == key ) || item is not null && KeyUsedIn.Count > 0 && key != item.Key )
		{
			ModelState.AddModelError( $"{nameof( Input )}.{nameof( Input.Key )}", ItemInput.KeyRule );
		}

		if ( !ModelState.IsValid ) return Page();

		var adding = item is null;

		if ( item is null )
		{
			var lastSort = await db.PriceItems.Where( i => i.PriceGroupId == group.Id ).MaxAsync( i => (int?)i.Sort ) ?? 0;
			item = new PriceItem { PriceGroup = group, Label = "", Sort = lastSort + 1 };
			db.PriceItems.Add( item );
		}

		item.Label = label;
		item.Key = key;
		item.PriceCents = Cents( Input.Price );
		item.Note = Text( Input.Note );

		var changedBy = User.FindFirstValue( ClaimTypes.Email )!;

		if ( adding )
		{
			await db.SaveChangesAsync();
			ContentHistoryWriter.AddCreated( db, item, IndexModel.Title, item.Label, changedBy, ClubTime.Now( time ) );
		}
		else if ( !ContentHistoryWriter.AddChanges( db, item, IndexModel.Title, item.Label, changedBy, ClubTime.Now( time ) ) )
		{
			TempData[ "Message" ] = ContentHistoryWriter.NothingChanged;
			return RedirectToGroup();
		}

		await db.SaveChangesAsync();

		TempData[ "Message" ] = adding ? $"Added {item.Label}." : $"Saved {item.Label}.";

		return RedirectToGroup();
	}

	/// <returns>The tracked group and item in the route (item null when adding); null when either isn't found.</returns>
	private async Task<( PriceGroup Group, PriceItem? Item )?> LoadAsync()
	{
		SiteCode = AdminSite.FromRoute( HttpContext )!;

		var group = await db.PriceGroups.SingleOrDefaultAsync( g => g.Id == GroupId && g.Site.Code == SiteCode && !g.IsDeleted );

		if ( group is null ) return null;

		GroupName = group.Name;
		GroupCode = group.Code;

		if ( Id is null ) return ( group, null );

		var item = await db.PriceItems.SingleOrDefaultAsync( i => i.Id == Id && i.PriceGroupId == group.Id && !i.IsDeleted );

		if ( item is null ) return null;

		uses = await DataValues.LoadUsesAsync( db );
		valuePrefix = await DataValues.PrefixAsync( db, item );
		KeyUsedIn = DataValues.UsedUnder( uses, valuePrefix );
		PanelUsage = valuePrefix is null ? null : await DataKeyUsage.LoadAsync( db, uses, item.Label, [ valuePrefix ], Request.PathBase );

		return ( group, item );
	}

	private RedirectToPageResult RedirectToGroup() => RedirectToPage( "/Admin/ProShop/Group", new { site = SiteCode, id = GroupId } );
}
