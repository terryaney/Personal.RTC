using System.Collections;
using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Rtc.Web.Pages.Admin.History;

public sealed class IndexModel( RtcDbContext db, TimeProvider time, MediaUploads uploads, BrochureDrafts drafts ) : PageModel
{
	/// <summary>One field a save changed; <paramref name="Now"/> is set only when the field has changed again since.</summary>
	/// <param name="Text">For staff text, the Before and After markdown with their previews; null for other fields.</param>
	/// <param name="List">For a program's levels or schedules, each one described before and after; null for other fields.</param>
	public sealed record Change( string Label, string Before, string After, string? Now, TextChange? Text, ListChange? List = null );

	/// <summary>Staff text before and after a save; an empty markdown string means the text was empty.</summary>
	public sealed record TextChange( string Before, string BeforeHtml, string After, string AfterHtml );

	/// <summary>The items a save changed, each described in plain text; items it left as they were are only named in <paramref name="Note"/>.</summary>
	public sealed record ListChange( IReadOnlyList<string> Before, IReadOnlyList<string> After, string? Note );

	/// <summary>One save; <paramref name="CanRestore"/> is false for an add, or when every field already has its Before value.</summary>
	/// <param name="IsText">True when every field the save changed is staff text.</param>
	public sealed record Version( int Id, string Title, HistoryAction Action, DateTime ChangedAt, string ChangedBy, IReadOnlyList<Change> Changes, bool CanRestore, bool IsText );

	/// <summary>The owner page's row id; null on a section page, whose rows are the route's site (or the club's).</summary>
	[BindProperty( SupportsGet = true, Name = "id" )]
	public int? RowId { get; set; }

	public const int CardsPerPage = 25;

	public const string MoveRestoreRefused = "Couldn't restore this change: another image now has that file name in that folder. Rename or move that image first.";

	public const string PromotionRestoreRefused = "Couldn't restore this promotion: its event or occurrence is deleted. Restore that from Events' View History first.";

	/// <summary>1 for the newest cards; each later page is older.</summary>
	[BindProperty( SupportsGet = true, Name = "p" )]
	public int PageNumber { get; set; } = 1;

	/// <summary>Seasons &amp; Hours during Seasonal Maintenance: <see cref="Seasons.IndexModel.ShowSeasons"/> (the draft's) or <see cref="Seasons.IndexModel.ShowExceptions"/> (live's); null shows both.</summary>
	[BindProperty( SupportsGet = true, Name = Seasons.IndexModel.ShowKey )]
	public string? HistoryView { get; set; }

	public bool HasOlder { get; private set; }

	public string SiteName { get; private set; } = "";

	/// <summary>Crumbs between the section and "Edit History"; empty on a section page.</summary>
	public IReadOnlyList<Crumb> Crumbs { get; private set; } = [];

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

		if ( Table == nameof( Site ) && RowId is null && siteId is not null )
		{
			// The Site row is edited on several pages, so each page's history shows its own saves plus its child rows (e.g. Booking Details' rates).
			var section = SiteSections.Find( Owner.Page );
			var title = section?.Title;
			var children = Seasons.IndexModel.HistoryTables( section?.ChildTables ?? [], Owner.Page, HistoryView );

			rows = db.ContentHistory.Where( h =>
				( h.TableName == nameof( Site ) && h.RowId == siteId && ( title == null || h.PageTitle == title ) )
				|| ( children.Contains( h.TableName ) && h.SiteId == siteId && ( h.TableName != nameof( Photo ) || h.PageTitle == title ) )
			);
		}
		else if ( RowId is null && siteId is null && SiteSections.Find( Owner.Page ) is { } clubSection && clubSection.ChildTables.Contains( Table ) )
		{
			var children = clubSection.ChildTables;
			rows = db.ContentHistory.Where( h => children.Contains( h.TableName ) && h.SiteId == null );
		}
		else if ( Owner.Page == Events.GalleryModel.PageName && RowId is not null )
		{
			var imageIds = db.MediaFiles.Where( m => m.EventOccurrenceId == RowId ).Select( m => m.Id );

			rows = db.ContentHistory.Where( h => h.SiteId == null && h.TableName == nameof( MediaFile ) && imageIds.Contains( h.RowId ) );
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
			var photoIds = db.Photos.Where( p => p.PriceGroupId == RowId ).Select( p => p.Id );

			rows = db.ContentHistory.Where( h => h.SiteId == siteId && (
				( h.TableName == nameof( PriceGroup ) && h.RowId == RowId )
				|| ( h.TableName == nameof( PriceItem ) && itemIds.Contains( h.RowId ) )
				|| ( h.TableName == nameof( Photo ) && photoIds.Contains( h.RowId ) )
			) );
		}
		else if ( Table == nameof( Update ) && RowId is not null )
		{
			var photoIds = db.Photos.Where( p => p.UpdateId == RowId ).Select( p => p.Id );

			rows = db.ContentHistory.Where( h => h.SiteId == null && (
				( h.TableName == nameof( Update ) && h.RowId == RowId )
				|| ( h.TableName == nameof( Photo ) && photoIds.Contains( h.RowId ) )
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

			if ( h.TableName is nameof( Update ) or nameof( Event ) or nameof( EventOccurrence ) or nameof( Site ) or nameof( Pro ) or nameof( MediaFile ) or nameof( PctGroup ) )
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

				var list = current.Entity is SiteProgram program ? ProgramList( program, beforeValue, afterValue ) : null;

				changes.Add( new Change(
					HistoryLabels.For( h.TableName, column ),
					before.ContainsKey( column ) ? Show( column, beforeValue, names ) : "-",
					Show( column, afterValue, names ),
					same ? null : Show( column, property.CurrentValue, names ),
					text,
					list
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

		if ( snapshot is null || snapshot.Action == HistoryAction.Added || snapshot.TableName == nameof( Member ) || await FindEntryAsync( snapshot ) is not { } entry ) return NotFound();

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

		if ( entry.Entity is MediaFile image && before.GetValueOrDefault( nameof( MediaFile.FilePath ) ) is string oldPath && oldPath != image.FilePath
			&& !await uploads.CanPointBackAsync( image, oldPath )
			&& !uploads.MoveBack( image, oldPath, before.GetValueOrDefault( nameof( MediaFile.ThumbPath ) ) as string ) )
		{
			TempData[ "Error" ] = MoveRestoreRefused;
			return RedirectToHistory();
		}

		foreach ( var ( column, value ) in before )
		{
			entry.Property( column ).CurrentValue = value;
		}

		if ( entry.Entity is MembershipDue { CoversHousehold: false } due )
		{
			await using var live = db.OpenLive();
			if ( await live.Memberships.AnyAsync( m => m.MembershipDueId == due.Id && ( m.IsPrimary || m.PrimaryMemberId != null ) ) )
			{
				TempData[ "Error" ] = "Move the household members to another membership before restoring a change that turns off Covers a Household.";
				return RedirectToHistory();
			}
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

				if ( entry.Entity is MediaFile restored )
				{
					await drafts.SyncMediaFilesAsync( [ restored.Id ] );
				}
				else if ( entry.Entity is Document document )
				{
					await drafts.SyncDocumentsAsync( [ document.Id ] );
				}
			}
			catch ( DbUpdateException )
			{
				TempData[ "Error" ] = "Couldn't restore that change: another item here already uses the same name or data value key.";
			}
		}

		return RedirectToHistory();
	}

	/// <returns>This history's URL showing page <paramref name="pageNumber"/>.</returns>
	public string PageUrl( int pageNumber ) => Query( pageNumber > 1 ? $"p={pageNumber}" : null );

	/// <summary>The Restore form's action, keeping <see cref="HistoryView"/> so it posts to the same database.</summary>
	public string RestoreAction => $"?handler=Restore{( ShowValue is { } show ? $"&{Seasons.IndexModel.ShowKey}={show}" : "" )}";

	// History has one route per owner page, so Url.Page and RedirectToPage can pick another owner's route.
	private LocalRedirectResult RedirectToHistory() => LocalRedirect( Query( null ) );

	private string? ShowValue => HistoryView is Seasons.IndexModel.ShowSeasons or Seasons.IndexModel.ShowExceptions ? HistoryView : null;

	private string Query( string? page )
	{
		var parts = new[] { page, ShowValue is { } show ? $"{Seasons.IndexModel.ShowKey}={show}" : null }.Where( p => p is not null ).ToList();
		return parts.Count == 0 ? HistoryPath : $"{HistoryPath}?{string.Join( "&", parts )}";
	}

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
		var images = await db.MediaFiles.AsNoTracking().ToDictionaryAsync( m => m.Id, m => m.FileName );

		return new Dictionary<string, IReadOnlyDictionary<int, string>>
		{
			[ nameof( EventOccurrence.ImageId ) ] = images,
			[ nameof( Photo.MediaFileId ) ] = images,
			[ nameof( Pro.PhotoId ) ] = images,
			[ nameof( MediaFile.FolderId ) ] = await db.MediaFolders.AsNoTracking().ToDictionaryAsync( f => f.Id, f => f.Name ),
			[ nameof( Update.EventOccurrenceId ) ] = ( await db.EventOccurrences.AsNoTracking().Include( o => o.Event ).ToListAsync() ).ToDictionary( o => o.Id, WhatsNew.UpdateLinks.EventName ),
			[ nameof( Event.SiteId ) ] = await db.Sites.AsNoTracking().ToDictionaryAsync( s => s.Id, s => s.Name ),
			[ nameof( EventOccurrence.EntryFormDocumentId ) ] = documents,
			[ nameof( Site.BrochureDocumentId ) ] = documents,
			[ nameof( PctGroup.MemberIds ) ] = await db.Members.AsNoTracking().ToDictionaryAsync( m => m.Id, m => m.FirstName + " " + m.LastName )
		};
	}

	/// <returns>A program's levels or schedules described one by one; schedules the save left as they were are named in the note, not shown.</returns>
	private static ListChange? ProgramList( SiteProgram program, object? before, object? after )
	{
		if ( before is List<ProgramLevel> or null && after is List<ProgramLevel> levelsAfter )
		{
			return new ListChange( Programs.ProgramText.Describe( before as List<ProgramLevel> ?? [] ), Programs.ProgramText.Describe( levelsAfter ), null );
		}

		if ( before is not ( List<ProgramSchedule> or null ) || after is not List<ProgramSchedule> schedulesAfter ) return null;

		var schedulesBefore = before as List<ProgramSchedule> ?? [];
		var levels = program.Levels;
		var oldText = schedulesBefore.Select( s => ( s.Name, Text: Programs.ProgramText.Describe( s, levels ) ) ).ToList();
		var newText = schedulesAfter.Select( s => ( s.Name, Text: Programs.ProgramText.Describe( s, levels ) ) ).ToList();
		var unchanged = oldText.Where( o => newText.Any( n => n.Text == o.Text ) ).Select( o => o.Name ).ToList();
		var order = oldText.Count == newText.Count && unchanged.Count == oldText.Count && !oldText.Select( o => o.Name ).SequenceEqual( newText.Select( n => n.Name ) )
			? $"Order: {string.Join( ", ", oldText.Select( o => o.Name ) )} → {string.Join( ", ", newText.Select( n => n.Name ) )}."
			: null;
		var note = string.Join( " ", new[] { unchanged.Count == 0 ? null : $"Unchanged: {string.Join( ", ", unchanged )}.", order }.Where( n => n is not null ) );

		return new ListChange(
			[ .. oldText.Where( o => !unchanged.Contains( o.Name ) ).Select( o => o.Text ) ],
			[ .. newText.Where( n => !oldText.Any( o => o.Text == n.Text ) ).Select( n => n.Text ) ],
			note.Length == 0 ? null : note
		);
	}

	/// <param name="names">Row names by column and id, from <see cref="RowNamesAsync"/>.</param>
	private static string Show( string column, object? value, IReadOnlyDictionary<string, IReadOnlyDictionary<int, string>>? names ) => value switch
	{
		null => "(empty)",
		int id when names?.GetValueOrDefault( column )?.GetValueOrDefault( id ) is { } name => name,
		string text => text,
		bool flag => flag ? "Yes" : "No",
		long bytes when column == nameof( Document.Bytes ) => DocumentUploads.SizeText( bytes ),
		int cents when column.EndsWith( "Cents", StringComparison.Ordinal ) => ( cents / 100m ).ToString( "C", CultureInfo.GetCultureInfo( "en-US" ) ),
		DateOnly date => date.ToString( "MMM d, yyyy", CultureInfo.InvariantCulture ),
		TimeOnly clock => clock.ToString( "h:mm tt", CultureInfo.InvariantCulture ),
		List<ProgramLevel> levels => levels.Count == 1 ? "1 level" : $"{levels.Count} levels",
		List<ProgramSchedule> schedules => schedules.Count == 1 ? "1 schedule" : $"{schedules.Count} schedules",
		List<int> ids when names?.GetValueOrDefault( column ) is { } byId => ids.Count == 0 ? "(none)" : string.Join( ", ", ids.Select( id => byId.GetValueOrDefault( id ) ?? $"#{id}" ) ),
		IEnumerable items => string.Join( "; ", items.Cast<object>() ) is { Length: > 0 } joined ? joined : "(none)",
		_ => Convert.ToString( value, CultureInfo.InvariantCulture ) ?? ""
	};
}
