using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Admin.Maintenance;

/// <summary>A site's Seasonal Maintenance checklist: one item per sub-nav section with a <see cref="SiteSections.Section.Checklist"/> note.</summary>
/// <param name="CurrentPage">The section page being viewed, or null on a page outside the site's sections (the dashboard).</param>
public sealed record MaintenanceChecklist( string SiteCode, string SiteName, DateTime StartedAt, IReadOnlyList<MaintenanceChecklist.Item> Items, string? CurrentPage )
{
	public sealed record Item( SiteSections.Section Section, bool Done );

	public int DoneCount => Items.Count( i => i.Done );

	public bool AllDone => DoneCount == Items.Count;

	public Item? Current => Items.FirstOrDefault( i => i.Section.Page == CurrentPage );

	/// <summary>The side panel pane's id, unique on a page that shows both sites' checklists.</summary>
	public string PaneId => $"checklist-{SiteCode}";

	/// <summary>The Cancel / Discard / Apply dialog, opened from the pane and the dashboard's row menu.</summary>
	public string LeaveModalId => $"{PaneId}-leave";

	public string ImportModalId => $"{PaneId}-ai";

	/// <summary>The cookie set by "Don't ask me again"; it holds <see cref="StartedAt"/>, so the next time the site enters the mode asks again.</summary>
	public string NoAskCookie => $"rtc-checklist-noask-{SiteCode}";

	public string NoAskValue => StartedAt.Ticks.ToString( System.Globalization.CultureInfo.InvariantCulture );

	/// <returns>True when a save on the current page should ask to tick its item.</returns>
	public bool AskAfterSave( HttpRequest request ) =>
		Current is { Done: false } && request.Cookies[ NoAskCookie ] != NoAskValue;

	/// <summary>The browser-session cookie listing the sections whose child pages saved a change in this mode: <see cref="NoAskValue"/>, then each section's <see cref="SiteSections.Section.Folder"/>, joined by dots so nothing needs escaping.</summary>
	public string EditedCookie => $"rtc-checklist-edited-{SiteCode}";

	public IReadOnlyList<string> EditedFolders( HttpRequest request ) =>
		request.Cookies[ EditedCookie ]?.Split( '.' ) is [ var started, .. var folders ] && started == NoAskValue ? folders : [];

	/// <returns>The cookie's value listing <paramref name="folders"/>; empty when there are none.</returns>
	public string EditedValue( IEnumerable<string> folders )
	{
		var list = folders.Distinct().ToList();
		return list.Count == 0 ? "" : string.Join( '.', [ NoAskValue, .. list ] );
	}

	public void WriteEdited( HttpResponse response, IEnumerable<string> folders )
	{
		var value = EditedValue( folders );
		if ( value.Length == 0 )
		{
			response.Cookies.Delete( EditedCookie, new() { Path = "/" } );
			return;
		}

		response.Cookies.Append( EditedCookie, value, new() { Path = "/", SameSite = SameSiteMode.Lax } );
	}

	/// <returns>Null when the site isn't in Seasonal Maintenance Mode.</returns>
	public static async Task<MaintenanceChecklist?> LoadAsync( RtcDbContext db, string siteCode, string? currentPage )
	{
		if ( db.DraftSite is not null )
		{
			await using var live = db.OpenLive();
			return await LoadAsync( live, siteCode, currentPage );
		}

		var site = await db.Sites.AsNoTracking()
			.Where( s => s.Code == siteCode && s.MaintenanceStartedAt != null )
			.Select( s => new { s.Id, s.Name, s.MaintenanceStartedAt } )
			.SingleOrDefaultAsync();

		if ( site is null ) return null;

		var done = await db.MaintenanceChecks.AsNoTracking()
			.Where( c => c.SiteId == site.Id )
			.Select( c => c.Page )
			.ToListAsync();

		return new( siteCode, site.Name, site.MaintenanceStartedAt!.Value,
			[ .. SiteSections.ForSite( siteCode ).Where( s => s.Checklist is not null ).Select( s => new Item( s, done.Contains( s.Page ) ) ) ],
			currentPage
		);
	}
}
