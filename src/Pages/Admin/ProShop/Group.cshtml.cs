using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Admin.History;
using static Rtc.Web.Pages.Admin.Forms.FormValues;

namespace Rtc.Web.Pages.Admin.ProShop;

public sealed class GroupModel( RtcDbContext db, TimeProvider time, MediaLibrary media ) : PageModel
{
	public sealed record PreviewRequest( string? Text );

	/// <param name="UsedIn">The page texts and code that use the item's values.</param>
	public sealed record ItemRow( int Id, string Label, string? Price, string? Note, IReadOnlyList<DataValues.UseLocation> UsedIn );

	[EditsTable( nameof( PriceGroup ) )]
	public sealed class GroupInput
	{
		public const string NameRule = "Enter 1 to 100 characters, not used by another group here.";
		public const string KeyRule = "Use lowercase letters, numbers and dashes (like strings), other than dues, rates, site, indoor or outdoor, not used by another group here, or leave it blank. A key that's in use can't change.";

		[Required, StringLength( 100 ), Rule( NameRule ), Display( Name = "Name" )]
		public string Name { get; set; } = "";

		[StringLength( 50 ), RegularExpression( "^[a-z0-9]+(-[a-z0-9]+)*$" ), Rule( KeyRule ), Display( Name = "Data Value Key" )]
		public string? Key { get; set; }

		[StringLength( 10000 ), Rule( StaffText.Rule ), Markdown, Display( Name = "Text" )]
		public string? Body { get; set; }
	}

	[BindProperty( SupportsGet = true )]
	public int? Id { get; set; }

	[BindProperty]
	public GroupInput Input { get; set; } = new();

	public string SiteCode { get; private set; } = "";

	/// <summary>The group's saved name, which the heading keeps while the form shows an unsaved one.</summary>
	public string? SavedName { get; private set; }

	/// <summary>A built-in service group, with its Photos, whose Text leads its page; it can't be deleted. A shop group's Text is a note under its items.</summary>
	public bool IsBuiltIn { get; private set; }

	/// <summary>The built-in group's code; null for a shop group or when adding.</summary>
	public string? GroupCode { get; private set; }

	public IReadOnlyList<ItemRow> Items { get; private set; } = [];

	/// <summary>The service's photo list; null unless the group is built in.</summary>
	public PhotoLists.View? Photos { get; private set; }

	/// <summary>The page texts and code that use the group's saved key; while there are any, the key can't change.</summary>
	public IReadOnlyList<DataValues.UseLocation> KeyUsedIn { get; private set; } = [];

	/// <summary>The side panel's Usage pane: every location using the row's key or values; null for a new row.</summary>
	public DataKeyUsage? PanelUsage { get; private set; }

	public IReadOnlyList<DataValues.Value> Values { get; private set; } = [];

	public StaffText.Result BodyPreview { get; private set; } = new( "", [] );

	public string PreviewUrl => Url.Page( "/Admin/ProShop/Group", "Preview", new { site = SiteCode } )!;

	private IReadOnlyList<DataValues.Use> uses = [];
	private string? valuePrefix;

	/// <param name="fields">The value's last name parts, e.g. "name".</param>
	public UsageChip Usage( params string[] fields ) => UsageChip.Value( fields[ 0 ], uses, valuePrefix is null ? [] : [ .. fields.Select( f => valuePrefix + f ) ] );

	public string Heading => SavedName is null ? "Add Price Group" : HeadingFor( SavedName );

	public static string HeadingFor( string name ) => name;

	public async Task<IActionResult> OnGetAsync()
	{
		if ( await LoadAsync() is not { } group ) return Id is null ? Page() : NotFound();

		Input = new GroupInput { Name = group.Name, Key = group.Key, Body = group.Body };
		BodyPreview = Render( Text( Input.Body ) );

		return Page();
	}

	public async Task<IActionResult> OnPostAsync()
	{
		var group = await LoadAsync();

		if ( Id is not null && group is null ) return NotFound();

		var siteId = await db.Sites.Where( s => s.Code == SiteCode ).Select( s => s.Id ).SingleAsync();
		var name = Input.Name?.Trim() ?? "";
		var key = Text( Input.Key );
		var others = db.PriceGroups.Where( g => g.SiteId == siteId && !g.IsDeleted && g.Id != Id );

		if ( name.Length > 0 && await others.AnyAsync( g => g.Name == name ) )
		{
			ModelState.AddModelError( $"{nameof( Input )}.{nameof( Input.Name )}", GroupInput.NameRule );
		}

		if ( key is not null && ( DataValues.ReservedGroupKeys.Contains( key ) || await others.AnyAsync( g => g.Key == key ) )
			|| group is not null && KeyUsedIn.Count > 0 && key != group.Key )
		{
			ModelState.AddModelError( $"{nameof( Input )}.{nameof( Input.Key )}", GroupInput.KeyRule );
		}

		BodyPreview = Render( Text( Input.Body ) );

		if ( BodyPreview.Blocks )
		{
			ModelState.AddModelError( $"{nameof( Input )}.{nameof( Input.Body )}", StaffText.Rule );
		}

		if ( !ModelState.IsValid ) return Page();

		var adding = group is null;

		if ( group is null )
		{
			var lastSort = await db.PriceGroups.Where( g => g.SiteId == siteId && g.Code == null ).MaxAsync( g => (int?)g.Sort ) ?? 0;
			group = new PriceGroup { SiteId = siteId, Name = "", Sort = lastSort + 1 };
			db.PriceGroups.Add( group );
		}

		group.Name = name;
		group.Key = key;
		group.Body = Text( Input.Body );

		var changedBy = User.FindFirstValue( ClaimTypes.Email )!;

		if ( adding )
		{
			await db.SaveChangesAsync();
			ContentHistoryWriter.AddCreated( db, group, IndexModel.Title, group.Name, changedBy, ClubTime.Now( time ) );
		}
		else if ( !ContentHistoryWriter.AddChanges( db, group, IndexModel.Title, group.Name, changedBy, ClubTime.Now( time ) ) )
		{
			TempData[ "Message" ] = ContentHistoryWriter.NothingChanged;
			return RedirectToPage( new { site = SiteCode, id = group.Id } );
		}

		await db.SaveChangesAsync();

		TempData[ "Message" ] = adding ? $"Added {group.Name}. Add its items below." : $"Saved {group.Name}.";

		return RedirectToPage( new { site = SiteCode, id = group.Id } );
	}

	public async Task<IActionResult> OnPostPreviewAsync( [FromBody] PreviewRequest request )
	{
		Values = await DataValues.LoadAsync( db );
		var result = Render( request.Text );

		return new JsonResult( new { html = result.Html, problems = result.Problems.Select( p => new { message = p.Message, blocks = p.Blocks } ) } );
	}

	public async Task<IActionResult> OnPostSortItemsAsync( [FromBody] int[] ids )
	{
		if ( await LoadAsync() is not { } group ) return NotFound();

		var items = await db.PriceItems.Where( i => i.PriceGroupId == group.Id && !i.IsDeleted ).ToListAsync();

		if ( !RowOrder.Apply( items, ids, i => i.Id, ( i, sort ) => i.Sort = sort ) )
		{
			TempData[ "Error" ] = RowOrder.StaleMessage;
			return new ConflictResult();
		}

		await db.SaveChangesAsync();

		return new NoContentResult();
	}

	public async Task<IActionResult> OnPostDeleteItemAsync( int itemId )
	{
		if ( await LoadAsync() is not { } group ) return NotFound();

		var item = await db.PriceItems.SingleOrDefaultAsync( i => i.Id == itemId && i.PriceGroupId == group.Id && !i.IsDeleted );

		if ( item is null ) return NotFound();

		item.IsDeleted = true;
		ContentHistoryWriter.AddChanges( db, item, IndexModel.Title, item.Label, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ), HistoryAction.Deleted );
		await db.SaveChangesAsync();

		TempData[ "Message" ] = $"Deleted {item.Label}. View History can restore it.";

		return RedirectToPage( new { site = SiteCode, id = group.Id } );
	}

	public async Task<IActionResult> OnPostAddPhotoAsync( PhotoLists.PhotoInput photoInput )
	{
		if ( await LoadAsync() is not { } group || !IsBuiltIn ) return NotFound();

		await PhotoLists.AddAsync( db, media, new( PhotoList.Service, Group: group ), photoInput.MediaFileId, TempData, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ) );

		return RedirectToPage( new { site = SiteCode, id = group.Id } );
	}

	public async Task<IActionResult> OnPostRemovePhotoAsync( int photoId )
	{
		if ( await LoadAsync() is not { } group || !IsBuiltIn ) return NotFound();

		if ( !await PhotoLists.RemoveAsync( db, new( PhotoList.Service, Group: group ), photoId, TempData, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ) ) ) return NotFound();

		return RedirectToPage( new { site = SiteCode, id = group.Id } );
	}

	public async Task<IActionResult> OnPostSortPhotosAsync( [FromBody] int[] ids )
	{
		if ( await LoadAsync() is not { } group || !IsBuiltIn ) return NotFound();

		return await PhotoLists.SortAsync( db, new( PhotoList.Service, Group: group ), ids, TempData );
	}

	private StaffText.Result Render( string? text ) =>
		StaffText.Render( text, DataValues.ByName( Values ), preview: true, Request.PathBase );

	/// <returns>The group in the route, tracked, with its items and photos listed; null when adding or not found.</returns>
	private async Task<PriceGroup?> LoadAsync()
	{
		SiteCode = AdminSite.FromRoute( HttpContext )!;
		Values = await DataValues.LoadAsync( db );

		if ( Id is null ) return null;

		var group = await db.PriceGroups.SingleOrDefaultAsync( g => g.Id == Id && g.Site.Code == SiteCode && !g.IsDeleted );

		if ( group is null ) return null;

		SavedName = group.Name;
		IsBuiltIn = group.Code is not null;
		GroupCode = group.Code;

		var items = await db.PriceItems.AsNoTracking()
			.Where( i => i.PriceGroupId == group.Id && !i.IsDeleted )
			.OrderBy( i => i.Sort ).ThenBy( i => i.Id )
			.ToListAsync();
		uses = await DataValues.LoadUsesAsync( db );

		valuePrefix = await DataValues.PrefixAsync( db, group );
		KeyUsedIn = DataValues.UsedUnder( uses, valuePrefix );
		PanelUsage = valuePrefix is null ? null : await DataKeyUsage.LoadAsync( db, uses, group.Name, [ valuePrefix ], Request.PathBase );
		Items =
		[
			.. items.Select( i => new ItemRow(
				i.Id, i.Label, i.PriceCents is { } cents ? Money( cents ) : null, i.Note,
				DataValues.UsedUnder( uses, group.Key is null || i.Key is null ? null : $"{SiteCode}.{group.Key}.{i.Key}." )
			) )
		];

		if ( IsBuiltIn )
		{
			Photos = await PhotoLists.LoadAsync( db, media, new( PhotoList.Service, Group: group ),
				new Dictionary<string, string> { [ AdminSite.RouteKey ] = SiteCode, [ "id" ] = group.Id.ToString( CultureInfo.InvariantCulture ) }
			);
		}

		return group;
	}

	private static string Money( int cents ) => ( cents / 100m ).ToString( "C", CultureInfo.GetCultureInfo( "en-US" ) );
}
