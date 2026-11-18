using System.Collections;
using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Rtc.Web.Data;
using Rtc.Web.Infrastructure;

namespace Rtc.Web.Pages.Admin.History;

public sealed class IndexModel( RtcDbContext db, TimeProvider time ) : PageModel
{
	/// <summary>One field a save changed; <paramref name="Now"/> is set only when the field has changed again since.</summary>
	public sealed record Change( string Column, string Before, string After, string? Now );

	/// <summary>One save; <paramref name="CanRestore"/> is false for an add, or when every field already has its Before value.</summary>
	public sealed record Version( int Id, string Title, HistoryAction Action, DateTime ChangedAt, string ChangedBy, IReadOnlyList<Change> Changes, bool CanRestore );

	[BindProperty( SupportsGet = true )]
	public string Table { get; set; } = "";

	/// <summary>The row's id; omitted for the <c>Site</c> table, whose row is the route's site.</summary>
	[BindProperty( SupportsGet = true )]
	public int? RowId { get; set; }

	/// <summary>The editor page to go back to, as a page name such as <c>/Admin/SiteDetails/Index</c>.</summary>
	[BindProperty( SupportsGet = true )]
	public string? Back { get; set; }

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
				|| ( children.Contains( h.TableName ) && h.SiteId == site.Id ) );
		}
		else if ( ContentHistoryWriter.FindTable( db, Table ) is not null && RowId is not null )
		{
			rows = db.ContentHistory.Where( h => h.TableName == Table && h.RowId == RowId && h.SiteId == site.Id );
		}
		else
		{
			return NotFound();
		}

		var history = await rows.AsNoTracking().OrderByDescending( h => h.ChangedAt ).ThenByDescending( h => h.Id ).ToListAsync();
		var versions = new List<Version>();
		foreach ( var h in history )
		{
			if ( await FindEntryAsync( h ) is not { } current )
			{
				continue;
			}

			var before = ContentHistoryWriter.Read( current.Metadata, h.BeforeJson );
			var after = ContentHistoryWriter.Read( current.Metadata, h.AfterJson );
			var changes = after.Keys.Union( before.Keys ).Select( column =>
			{
				var property = current.Property( column );
				var afterValue = after.GetValueOrDefault( column );
				var same = property.Metadata.GetValueComparer().Equals( property.CurrentValue, afterValue );
				return new Change(
					column,
					before.TryGetValue( column, out var beforeValue ) ? Show( column, beforeValue ) : "—",
					Show( column, afterValue ),
					same ? null : Show( column, property.CurrentValue ) );
			} ).ToList();
			var canRestore = h.Action != HistoryAction.Added
				&& before.Any( b => !current.Property( b.Key ).Metadata.GetValueComparer().Equals( b.Value, current.Property( b.Key ).CurrentValue ) );
			versions.Add( new Version( h.Id, h.ItemName ?? h.PageTitle, h.Action, h.ChangedAt, h.ChangedBy, changes, canRestore ) );
		}
		Versions = versions;
		return Page();
	}

	public async Task<IActionResult> OnPostRestoreAsync( int historyId )
	{
		var site = await LoadSiteAsync();
		var snapshot = await db.ContentHistory.AsNoTracking().SingleOrDefaultAsync( h => h.Id == historyId && h.SiteId == site.Id );
		if ( snapshot is null || snapshot.Action == HistoryAction.Added || await FindEntryAsync( snapshot ) is not { } entry )
		{
			return NotFound();
		}

		foreach ( var ( column, value ) in ContentHistoryWriter.Read( entry.Metadata, snapshot.BeforeJson ) )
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
				TempData[ "Error" ] = "Couldn't restore that change: another rate here already uses the same name or token key.";
			}
		}

		var values = new RouteValueDictionary { [ AdminSite.RouteKey ] = AdminSite.FromRoute( HttpContext ), [ "table" ] = Table, [ "back" ] = Back };
		if ( RowId is not null )
		{
			values[ "rowId" ] = RowId;
		}
		return RedirectToPage( values );
	}

	private async Task<Site> LoadSiteAsync()
	{
		var code = AdminSite.FromRoute( HttpContext );
		var site = await db.Sites.SingleAsync( s => s.Code == code );
		SiteName = site.Name;
		BackUrl = Back is null ? null : Url.Page( Back, new { site = code } );
		return site;
	}

	private async Task<EntityEntry?> FindEntryAsync( ContentHistory h ) =>
		ContentHistoryWriter.FindTable( db, h.TableName ) is { } type && await db.FindAsync( type.ClrType, h.RowId ) is { } entity ? db.Entry( entity ) : null;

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
