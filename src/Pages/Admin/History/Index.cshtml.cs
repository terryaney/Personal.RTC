using System.Collections;
using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Rtc.Web.Pages.Admin.History;

public sealed class IndexModel( RtcDbContext db, TimeProvider time ) : PageModel
{
	/// <summary>One field a save changed; <paramref name="Now"/> is set only when the field has changed again since.</summary>
	/// <param name="Text">For staff text, the Before and After markdown with their previews; null for other fields.</param>
	public sealed record Change( string Label, string Before, string After, string? Now, TextChange? Text );

	/// <summary>Staff text before and after a save; an empty markdown string means the text was empty.</summary>
	public sealed record TextChange( string Before, string BeforeHtml, string After, string AfterHtml );

	/// <summary>One save; <paramref name="CanRestore"/> is false for an add, or when every field already has its Before value.</summary>
	/// <param name="IsText">True when every field the save changed is staff text.</param>
	public sealed record Version( int Id, string Title, HistoryAction Action, DateTime ChangedAt, string ChangedBy, IReadOnlyList<Change> Changes, bool CanRestore, bool IsText );

	[BindProperty( SupportsGet = true )]
	public string Table { get; set; } = "";

	/// <summary>The row's id; omitted for the <c>Site</c> table, whose row is the route's site.</summary>
	[BindProperty( SupportsGet = true )]
	public int? RowId { get; set; }

	/// <summary>The editor page to go back to, as a page name such as <c>/Admin/SiteDetails/Index</c>.</summary>
	[BindProperty( SupportsGet = true )]
	public string? Back { get; set; }

	/// <summary>The <c>id</c> route value of the <see cref="Back"/> page, for an editor of one row (a price group).</summary>
	[BindProperty( SupportsGet = true )]
	public int? BackId { get; set; }

	public const int CardsPerPage = 25;

	/// <summary>1 for the newest cards; each later page is older.</summary>
	[BindProperty( SupportsGet = true, Name = "p" )]
	public int PageNumber { get; set; } = 1;

	public bool HasOlder { get; private set; }

	public string SiteName { get; private set; } = "";

	public string? BackUrl { get; private set; }

	public IReadOnlyList<Version> Versions { get; private set; } = [];

	public async Task<IActionResult> OnGetAsync()
	{
		var site = await LoadSiteAsync();
		IQueryable<ContentHistory> rows;

		if ( Table == nameof( Site ) && RowId is null )
		{
			// The Site row is edited on several pages, so each page's history shows its own saves plus its child rows (e.g. Court Details' rates).
			var section = SiteSections.Find( Back );
			var title = section?.Title;
			var children = section?.ChildTables ?? [];

			rows = db.ContentHistory.Where( h =>
				( h.TableName == nameof( Site ) && h.RowId == site.Id && ( title == null || h.PageTitle == title ) )
				|| ( children.Contains( h.TableName ) && h.SiteId == site.Id )
			);
		}
		else if ( Table == nameof( PriceGroup ) && RowId is not null )
		{
			var itemIds = db.PriceItems.Where( i => i.PriceGroupId == RowId ).Select( i => i.Id );

			rows = db.ContentHistory.Where( h => h.SiteId == site.Id && (
				( h.TableName == nameof( PriceGroup ) && h.RowId == RowId )
				|| ( h.TableName == nameof( PriceItem ) && itemIds.Contains( h.RowId ) )
			) );
		}
		else if ( ContentHistoryWriter.FindTable( db, Table ) is not null && RowId is not null )
		{
			rows = db.ContentHistory.Where( h => h.TableName == Table && h.RowId == RowId && h.SiteId == site.Id );
		}
		else
		{
			return NotFound();
		}

		if ( PageNumber < 1 ) return NotFound();

		var history = await rows.AsNoTracking()
			.OrderByDescending( h => h.ChangedAt ).ThenByDescending( h => h.Id )
			.Skip( ( PageNumber - 1 ) * CardsPerPage )
			.Take( CardsPerPage + 1 )
			.ToListAsync();

		if ( PageNumber > 1 && history.Count == 0 ) return NotFound();

		HasOlder = history.Count > CardsPerPage;
		history = history[ ..Math.Min( history.Count, CardsPerPage ) ];

		var versions = new List<Version>();
		IReadOnlyDictionary<string, string?>? values = null;

		foreach ( var h in history )
		{
			if ( await FindEntryAsync( h ) is not { } current ) continue;

			var before = ContentHistoryWriter.Read( current.Metadata, h.BeforeJson );
			var after = ContentHistoryWriter.Read( current.Metadata, h.AfterJson );
			var changes = new List<Change>();

			foreach ( var column in after.Keys.Union( before.Keys ) )
			{
				var property = current.Property( column );
				var afterValue = after.GetValueOrDefault( column );
				var same = property.Metadata.GetValueComparer().Equals( property.CurrentValue, afterValue );
				before.TryGetValue( column, out var beforeValue );
				TextChange? text = null;

				if ( HistoryLabels.IsMarkdown( h.TableName, column ) )
				{
					values ??= DataValues.ByName( await DataValues.LoadAsync( db ) );
					var beforeText = beforeValue as string ?? "";
					var afterText = afterValue as string ?? "";
					text = new TextChange( beforeText, Preview( beforeText, values ), afterText, Preview( afterText, values ) );
				}

				changes.Add( new Change(
					HistoryLabels.For( h.TableName, column ),
					before.ContainsKey( column ) ? Show( column, beforeValue ) : "—",
					Show( column, afterValue ),
					same ? null : Show( column, property.CurrentValue ),
					text
				) );
			}

			var canRestore = h.Action != HistoryAction.Added
				&& before.Any( b => !current.Property( b.Key ).Metadata.GetValueComparer().Equals( b.Value, current.Property( b.Key ).CurrentValue ) );
			var isText = changes.Count > 0 && changes.All( c => c.Text is not null );
			var title = isText && h.ItemName is not null ? $"{h.PageTitle}: {h.ItemName}" : h.ItemName ?? h.PageTitle;

			versions.Add( new Version( h.Id, title, h.Action, h.ChangedAt, h.ChangedBy, changes, canRestore, isText ) );
		}

		Versions = versions;

		return Page();
	}

	public async Task<IActionResult> OnPostRestoreAsync( int historyId )
	{
		var site = await LoadSiteAsync();
		var snapshot = await db.ContentHistory.AsNoTracking().SingleOrDefaultAsync( h => h.Id == historyId && h.SiteId == site.Id );

		if ( snapshot is null || snapshot.Action == HistoryAction.Added || await FindEntryAsync( snapshot ) is not { } entry ) return NotFound();

		// The restore's history row takes its site from a parent row when the row has no SiteId (a PriceItem's group).
		foreach ( var reference in entry.References )
		{
			await reference.LoadAsync();
		}

		var before = ContentHistoryWriter.Read( entry.Metadata, snapshot.BeforeJson );

		if ( before.TryGetValue( nameof( PriceGroup.Key ), out var key ) && !Equals( key, entry.Property( nameof( PriceGroup.Key ) ).CurrentValue )
			&& DataValues.UsedUnder( await DataValues.LoadUsesAsync( db ), await DataValues.PrefixAsync( db, entry.Entity ) ) is { Count: > 0 } usedIn )
		{
			TempData[ "Error" ] = DataValues.KeyRestoreRefused( usedIn );
			return RedirectToHistory();
		}

		foreach ( var ( column, value ) in before )
		{
			entry.Property( column ).CurrentValue = value;
		}

		if ( ContentHistoryWriter.AddChanges( db, entry.Entity, snapshot.PageTitle, snapshot.ItemName, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ), HistoryAction.Restored ) )
		{
			try
			{
				await db.SaveChangesAsync();
				TempData[ "Message" ] = $"Restored the change saved {snapshot.ChangedAt:MMM d, yyyy h:mm tt}.";
			}
			catch ( DbUpdateException )
			{
				TempData[ "Error" ] = "Couldn't restore that change: another item here already uses the same name or data value key.";
			}
		}

		return RedirectToHistory();
	}

	/// <returns>This history's URL showing page <paramref name="pageNumber"/>.</returns>
	public string? PageUrl( int pageNumber )
	{
		var values = RouteValues();

		if ( pageNumber > 1 )
		{
			values[ "p" ] = pageNumber;
		}

		return Url.Page( "/Admin/History/Index", values );
	}

	private RedirectToPageResult RedirectToHistory() => RedirectToPage( RouteValues() );

	private RouteValueDictionary RouteValues()
	{
		var values = new RouteValueDictionary { [ AdminSite.RouteKey ] = AdminSite.FromRoute( HttpContext ), [ "table" ] = Table, [ "back" ] = Back, [ "backId" ] = BackId };

		if ( RowId is not null )
		{
			values[ "rowId" ] = RowId;
		}

		return values;
	}

	private async Task<Site> LoadSiteAsync()
	{
		var code = AdminSite.FromRoute( HttpContext );
		var site = await db.Sites.SingleAsync( s => s.Code == code );

		SiteName = site.Name;
		BackUrl = Back is null ? null : Url.Page( Back, new { site = code, id = BackId } );

		return site;
	}

	private async Task<EntityEntry?> FindEntryAsync( ContentHistory h ) =>
		ContentHistoryWriter.FindTable( db, h.TableName ) is { } type && await db.FindAsync( type.ClrType, h.RowId ) is { } entity ? db.Entry( entity ) : null;

	private string Preview( string markdown, IReadOnlyDictionary<string, string?> values ) =>
		markdown.Length == 0 ? "" : StaffText.Render( markdown, values, preview: true, Request.PathBase ).Html;

	private static string Show( string column, object? value ) => value switch
	{
		null => "(empty)",
		string text => text,
		bool flag => flag ? "Yes" : "No",
		int cents when column.EndsWith( "Cents", StringComparison.Ordinal ) => ( cents / 100m ).ToString( "C", CultureInfo.GetCultureInfo( "en-US" ) ),
		DateOnly date => date.ToString( "MMM d, yyyy", CultureInfo.InvariantCulture ),
		TimeOnly clock => clock.ToString( "h:mm tt", CultureInfo.InvariantCulture ),
		IEnumerable items => string.Join( "; ", items.Cast<object>() ) is { Length: > 0 } joined ? joined : "(none)",
		_ => Convert.ToString( value, CultureInfo.InvariantCulture ) ?? ""
	};
}
