using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Admin;

public sealed class IndexModel( RtcDbContext db, BrochureDrafts drafts, TimeProvider time ) : PageModel
{
	/// <summary>A site row, or the club's; <paramref name="LastChangedAt"/> is null when no one has saved it since the import.</summary>
	/// <param name="Page">The area's first sub-nav page, which Manage opens.</param>
	/// <param name="HasDraft">The site is in Seasonal Maintenance Mode with a draft; <paramref name="DraftLast"/> is its latest save, null before the first.</param>
	public sealed record SiteRow( string Code, string Name, string Page, DateTime? LastChangedAt, string? LastChangedBy, bool HasDraft = false, (DateTime At, string By)? DraftLast = null );

	public DateOnly Today { get; private set; }

	public IReadOnlyList<SiteRow> Sites { get; private set; } = [];

	/// <summary>The checklist of each site in Seasonal Maintenance Mode.</summary>
	public IReadOnlyList<Maintenance.MaintenanceChecklist> Checklists { get; private set; } = [];

	public Maintenance.MaintenanceChecklist? ChecklistFor( string code ) => Checklists.FirstOrDefault( c => c.SiteCode == code );

	public IReadOnlyList<Update> LiveNow { get; private set; } = [];

	public IReadOnlyList<Update> EndingThisWeek { get; private set; } = [];

	public IReadOnlyList<Update> Scheduled { get; private set; } = [];

	public async Task OnGetAsync()
	{
		Today = ClubTime.Today( time );
		var weekEnd = Today.AddDays( 7 );

		var sitePage = SiteSections.All[ 0 ].Page;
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

		Sites = [ new SiteRow( AdminSite.Club, AdminSite.ClubName, SiteSections.Club[ 0 ].Page, clubLast?.ChangedAt, clubLast?.ChangedBy ), .. sites ];

		var checklists = new List<Maintenance.MaintenanceChecklist>();
		foreach ( var site in sites )
		{
			if ( await Maintenance.MaintenanceChecklist.LoadAsync( db, site.Code, null ) is { } checklist )
			{
				checklists.Add( checklist );
			}
		}

		Checklists = checklists;

		var updates = await db.Updates.AsNoTracking()
			.Where( u => !u.IsDeleted && ( u.ShowUntil == null || u.ShowUntil >= Today ) )
			.OrderBy( u => u.Sort )
			.ToListAsync();

		LiveNow = [ .. updates.Where( u => u.ShowFrom == null || u.ShowFrom <= Today ) ];
		EndingThisWeek = [ .. LiveNow.Where( u => u.ShowUntil <= weekEnd ).OrderBy( u => u.ShowUntil ) ];
		Scheduled = [ .. updates.Where( u => u.ShowFrom > Today ).OrderBy( u => u.ShowFrom ) ];
	}
}
