using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Admin;

public sealed class IndexModel( RtcDbContext db, BrochureDrafts drafts, TimeProvider time ) : PageModel
{
	/// <summary>A site row, or the club's; <paramref name="LastChangedAt"/> is null when no one has saved it since the import.</summary>
	/// <param name="Page">The area's dashboard, which Manage opens.</param>
	/// <param name="HasDraft">The site is in Seasonal Maintenance Mode with a draft; <paramref name="DraftLast"/> is its latest save, null before the first.</param>
	public sealed record SiteRow( string Code, string Name, string Page, DateTime? LastChangedAt, string? LastChangedBy, bool HasDraft = false, (DateTime At, string By)? DraftLast = null );

	public DateOnly Today { get; private set; }

	public IReadOnlyList<SiteRow> Sites { get; private set; } = [];

	/// <summary>The checklist of each site in Seasonal Maintenance Mode.</summary>
	public IReadOnlyList<Maintenance.MaintenanceChecklist> Checklists { get; private set; } = [];

	public Maintenance.MaintenanceChecklist? ChecklistFor( string code ) => Checklists.FirstOrDefault( c => c.SiteCode == code );

	/// <summary>The AI Brochure Import dialog of each site in Seasonal Maintenance Mode.</summary>
	public IReadOnlyList<Maintenance.BrochureImport> Imports { get; private set; } = [];

	public IReadOnlyList<Update> LiveNow { get; private set; } = [];

	public IReadOnlyList<Update> EndingThisWeek { get; private set; } = [];

	public IReadOnlyList<Update> Scheduled { get; private set; } = [];

	/// <summary>The picked site's code, or null for Auto.</summary>
	public string? SeasonPicked { get; private set; }

	public IReadOnlyList<CurrentSeason.Turn> SeasonTurns { get; private set; } = [];

	public string SeasonToday => SeasonPicked ?? CurrentSeason.Auto( SeasonTurns, Today );

	/// <param name="season">A site code, or "auto".</param>
	public async Task<IActionResult> OnPostCurrentSeasonAsync( string? season )
	{
		var settings = await db.ClubSettings.SingleAsync();
		var site = await db.Sites.SingleOrDefaultAsync( s => s.Code == season );
		if ( site is null && season != "auto" ) return BadRequest();

		settings.CurrentSeasonSiteId = site?.Id;
		await db.SaveChangesAsync();

		TempData[ "Message" ] = site is null ? "Current Season is Auto." : $"Current Season is {site.Name.Replace( " Site", "" )}.";

		return RedirectToPage();
	}

	public async Task OnGetAsync()
	{
		Today = ClubTime.Today( time );

		var allSites = await db.Sites.AsNoTracking().ToListAsync();
		var pickedId = await db.ClubSettings.Select( s => s.CurrentSeasonSiteId ).SingleOrDefaultAsync();
		SeasonPicked = allSites.FirstOrDefault( s => s.Id == pickedId )?.Code;
		SeasonTurns = CurrentSeason.Turns( allSites );
		var weekEnd = Today.AddDays( 7 );

		var sitePage = Area.IndexModel.PageName;
		var sites = await db.Sites.AsNoTracking()
			.OrderBy( s => s.Id )
			.Select( s => new
			{
				s.Code,
				s.Name,
				Last = db.ContentHistory
					.Where( h => h.SiteId == s.Id )
					.OrderByDescending( h => h.ChangedAt )
					.Select( h => new { h.ChangedAt, h.ChangedBy } )
					.FirstOrDefault()
			} )
			.Select( s => new SiteRow( s.Code, s.Name, sitePage, s.Last == null ? null : s.Last.ChangedAt, s.Last == null ? null : s.Last.ChangedBy, false, null ) )
			.ToListAsync();

		var clubLast = await db.ContentHistory.AsNoTracking()
			.Where( h => h.SiteId == null )
			.OrderByDescending( h => h.ChangedAt )
			.Select( h => new { h.ChangedAt, h.ChangedBy } )
			.FirstOrDefaultAsync();

		for ( var i = 0; i < sites.Count; i++ )
		{
			if ( drafts.Exists( sites[ i ].Code ) )
			{
				sites[ i ] = sites[ i ] with { HasDraft = true, DraftLast = await drafts.LastChangeAsync( sites[ i ].Code ) };
			}
		}

		Sites = [ new SiteRow( AdminSite.Club, AdminSite.ClubName, Area.IndexModel.PageName, clubLast?.ChangedAt, clubLast?.ChangedBy ), .. sites ];

		var checklists = new List<Maintenance.MaintenanceChecklist>();
		foreach ( var site in sites )
		{
			if ( await Maintenance.MaintenanceChecklist.LoadAsync( db, site.Code, null ) is { } checklist )
			{
				checklists.Add( checklist );
			}
		}

		Checklists = checklists;

		if ( checklists.Count > 0 )
		{
			var documents = await db.Documents.AsNoTracking().Where( d => !d.IsDeleted ).ToListAsync();
			Imports = [ .. checklists.Select( c => new Maintenance.BrochureImport( c, documents, allSites.Single( s => s.Code == c.SiteCode ).BrochureDocumentId, System.IO.File.Exists( drafts.ProcessedPath( c.SiteCode ) ) || System.IO.File.Exists( drafts.AppliedPath( c.SiteCode ) ) ) ) ];
		}

		var updates = await db.Updates.AsNoTracking()
			.Where( u => !u.IsDeleted && ( u.ShowUntil == null || u.ShowUntil >= Today ) )
			.OrderBy( u => u.Sort )
			.ToListAsync();

		LiveNow = [ .. updates.Where( u => u.ShowFrom == null || u.ShowFrom <= Today ) ];
		EndingThisWeek = [ .. LiveNow.Where( u => u.ShowUntil <= weekEnd ).OrderBy( u => u.ShowUntil ) ];
		Scheduled = [ .. updates.Where( u => u.ShowFrom > Today ).OrderBy( u => u.ShowFrom ) ];
	}
}
