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

	/// <summary>The owner page's row id; null on a section page, whose rows are the route's site (or the club's).</summary>
	[BindProperty( SupportsGet = true, Name = "id" )]
	public int? RowId { get; set; }

	public const int CardsPerPage = 25;

	public const string PromotionRestoreRefused = "Couldn't restore this promotion: its event or occurrence is deleted. Restore that from Events' View History first.";

	/// <summary>1 for the newest cards; each later page is older.</summary>
	[BindProperty( SupportsGet = true, Name = "p" )]
	public int PageNumber { get; set; } = 1;

	public bool HasOlder { get; private set; }

	public string SiteName { get; private set; } = "";

	/// <summary>Crumbs between the section and "Edit History"; empty on a section page.</summary>
	public IReadOnlyList<Crumb> Crumbs { get; private set; } = [];

	/// <summary>The page this history belongs to: the crumb before "Edit History", for the header's return button.</summary>
	public Crumb Back { get; private set; } = new( "", null );

	public IReadOnlyList<Version> Versions { get; private set; } = [];

	private HistoryOwner Owner => HttpContext.GetEndpoint()!.Metadata.GetRequiredMetadata<HistoryOwner>();

	private string Table => Owner.Table;

	/// <summary>History's own URL, without a query.</summary>
	private string HistoryPath => $"{Request.PathBase}{Request.Path}";

	public async Task<IActionResult> OnGetAsync()
	{
		var siteId = await LoadAreaAsync();
		var ownerUrl = HistoryPath[ ..HistoryPath.LastIndexOf( '/' ) ];
		IQueryable<ContentHistory> rows;

		if ( Owner.Crumbs is { } crumbs )
		{
			if ( await crumbs( db, Url, RouteData.Values, ownerUrl ) is not { } list ) return NotFound();
			Crumbs = list;
		}

		Back = Crumbs.Count > 0 ? Crumbs[ ^1 ] : new( SiteSections.TitleOf( Owner.Page ) ?? "", ownerUrl );

		if ( Table == nameof( Site ) && RowId is null && siteId is not null )
		{
			// The Site row is edited on several pages, so each page's history shows its own saves plus its child rows (e.g. Court Details' rates).
			var section = SiteSections.Find( Owner.Page );
			var title = section?.Title;
			var children = section?.ChildTables ?? [];

			rows = db.ContentHistory.Where( h =>
				( h.TableName == nameof( Site ) && h.RowId == siteId && ( title == null || h.PageTitle == title ) )
				|| ( children.Contains( h.TableName ) && h.SiteId == siteId )
			);
		}
		else if ( RowId is null && siteId is null && SiteSections.Find( Owner.Page ) is { } clubSection && clubSection.ChildTables.Contains( Table ) )
		{
			var children = clubSection.ChildTables;
			rows = db.ContentHistory.Where( h => children.Contains( h.TableName ) && h.SiteId == null );
		}
		else if ( Table == nameof( Event ) && RowId is not null )
		{
			var occurrenceIds = db.EventOccurrences.Where( o => o.EventId == RowId ).Select( o => o.Id );

			rows = db.ContentHistory.Where( h => h.SiteId == null && (
				( h.TableName == nameof( Event ) && h.RowId == RowId )
				|| ( h.TableName == nameof( EventOccurrence ) && occurrenceIds.Contains( h.RowId ) )
			) );
		}
		else if ( Table == nameof( PriceGroup ) && RowId is not null )
		{
			var itemIds = db.PriceItems.Where( i => i.PriceGroupId == RowId ).Select( i => i.Id );

			rows = db.ContentHistory.Where( h => h.SiteId == siteId && (
				( h.TableName == nameof( PriceGroup ) && h.RowId == RowId )
				|| ( h.TableName == nameof( PriceItem ) && itemIds.Contains( h.RowId ) )
			) );
		}
		else if ( ContentHistoryWriter.FindTable( db, Table ) is not null && RowId is not null )
		{
			rows = db.ContentHistory.Where( h => h.TableName == Table && h.RowId == RowId && h.SiteId == siteId );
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
		IReadOnlyDictionary<string, IReadOnlyDictionary<int, string>>? names = null;

		foreach ( var h in history )
		{
			if ( await FindEntryAsync( h ) is not { } current ) continue;

			if ( h.TableName is nameof( Update ) or nameof( Event ) or nameof( EventOccurrence ) or nameof( Site ) )
			{
				names ??= await RowNamesAsync();
			}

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
					before.ContainsKey( column ) ? Show( column, beforeValue, names ) : "—",
					Show( column, afterValue, names ),
					same ? null : Show( column, property.CurrentValue, names ),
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
		var siteId = await LoadAreaAsync();
		var snapshot = await db.ContentHistory.AsNoTracking().SingleOrDefaultAsync( h => h.Id == historyId && h.SiteId == siteId );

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

		if ( entry.Entity is Update { IsDeleted: false, EventOccurrenceId: { } occurrenceId }
			&& await db.EventOccurrences.AnyAsync( o => o.Id == occurrenceId && ( o.IsDeleted || o.Event.IsDeleted ) ) )
		{
			TempData[ "Error" ] = PromotionRestoreRefused;
			return RedirectToHistory();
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
	public string PageUrl( int pageNumber ) => pageNumber > 1 ? $"{HistoryPath}?p={pageNumber}" : HistoryPath;

	// History has one route per owner page, so Url.Page and RedirectToPage can pick another owner's route.
	private LocalRedirectResult RedirectToHistory() => LocalRedirect( HistoryPath );

	/// <returns>The route's site id; null for the club, whose rows have no site.</returns>
	private async Task<int?> LoadAreaAsync()
	{
		var code = AdminSite.FromRoute( HttpContext );

		if ( code == AdminSite.Club )
		{
			SiteName = AdminSite.ClubName;
			return null;
		}

		var site = await db.Sites.SingleAsync( s => s.Code == code );
		SiteName = site.Name;

		return site.Id;
	}

	private async Task<EntityEntry?> FindEntryAsync( ContentHistory h ) =>
		ContentHistoryWriter.FindTable( db, h.TableName ) is { } type && await db.FindAsync( type.ClrType, h.RowId ) is { } entity ? db.Entry( entity ) : null;

	private string Preview( string markdown, IReadOnlyDictionary<string, string?> values ) =>
		markdown.Length == 0 ? "" : StaffText.Render( markdown, values, preview: true, Request.PathBase ).Html;

	/// <returns>Row names by id for each column that holds another row's id, so History shows a name, not a number.</returns>
	private async Task<IReadOnlyDictionary<string, IReadOnlyDictionary<int, string>>> RowNamesAsync()
	{
		var documents = await db.Documents.AsNoTracking().ToDictionaryAsync( d => d.Id, d => d.Title );

		return new Dictionary<string, IReadOnlyDictionary<int, string>>
		{
			[ nameof( Update.EventOccurrenceId ) ] = ( await db.EventOccurrences.AsNoTracking().Include( o => o.Event ).ToListAsync() ).ToDictionary( o => o.Id, WhatsNew.UpdateLinks.EventName ),
			[ nameof( Event.SiteId ) ] = await db.Sites.AsNoTracking().ToDictionaryAsync( s => s.Id, s => s.Name ),
			[ nameof( EventOccurrence.EntryFormDocumentId ) ] = documents,
			[ nameof( Site.BrochureDocumentId ) ] = documents
		};
	}

	/// <param name="names">Row names by column and id, from <see cref="RowNamesAsync"/>.</param>
	private static string Show( string column, object? value, IReadOnlyDictionary<string, IReadOnlyDictionary<int, string>>? names ) => value switch
	{
		null => "(empty)",
		int id when names?.GetValueOrDefault( column )?.GetValueOrDefault( id ) is { } name => name,
		string text => text,
		bool flag => flag ? "Yes" : "No",
		int cents when column.EndsWith( "Cents", StringComparison.Ordinal ) => ( cents / 100m ).ToString( "C", CultureInfo.GetCultureInfo( "en-US" ) ),
		DateOnly date => date.ToString( "MMM d, yyyy", CultureInfo.InvariantCulture ),
		TimeOnly clock => clock.ToString( "h:mm tt", CultureInfo.InvariantCulture ),
		IEnumerable items => string.Join( "; ", items.Cast<object>() ) is { Length: > 0 } joined ? joined : "(none)",
		_ => Convert.ToString( value, CultureInfo.InvariantCulture ) ?? ""
	};
}
