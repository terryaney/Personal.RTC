using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Admin;

public sealed class IndexModel( RtcDbContext db, BrochureDrafts drafts, TimeProvider time ) : PageModel
{
	/// <param name="Page">The area's dashboard, which Manage opens.</param>
	public sealed record SiteRow( string Code, string Name, string Page );

	public DateOnly Today { get; private set; }

	/// <param name="Id">The occurrence's id, which Add Photos opens the gallery of.</param>
	public sealed record EventToday( int EventId, int Id, string Title );

	/// <summary>Events running today, each with an Add Photos button; empty unless the user edits content.</summary>
	public IReadOnlyList<EventToday> EventsToday { get; private set; } = [];

	public IReadOnlyList<SiteRow> Sites { get; private set; } = [];

	/// <summary>The checklist of each site in Seasonal Maintenance Mode.</summary>
	public IReadOnlyList<Maintenance.MaintenanceChecklist> Checklists { get; private set; } = [];

	public Maintenance.MaintenanceChecklist? ChecklistFor( string code ) => Checklists.FirstOrDefault( c => c.SiteCode == code );

	/// <summary>The Start Seasonal Maintenance dialog of each site not in Seasonal Maintenance Mode.</summary>
	public IReadOnlyList<Maintenance.NewSeasons> Starts { get; private set; } = [];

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
		if ( !User.EditsContent() ) return StatusCode( StatusCodes.Status403Forbidden );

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
		var edits = User.EditsContent();

		if ( edits )
		{
			var today = Today;
			EventsToday = await db.EventOccurrences.AsNoTracking()
				.Where( o => !o.Event.IsDeleted && o.FirstDate <= today && ( o.LastDate ?? o.FirstDate ) >= today )
				.OrderBy( o => o.StartTime )
				.Select( o => new EventToday( o.EventId, o.Id, o.Title ?? o.Event.Title ) )
				.ToListAsync();
		}

		var allSites = await db.Sites.AsNoTracking().ToListAsync();
		var pickedId = await db.ClubSettings.Select( s => s.CurrentSeasonSiteId ).SingleOrDefaultAsync();
		SeasonPicked = allSites.FirstOrDefault( s => s.Id == pickedId )?.Code;
		SeasonTurns = CurrentSeason.Turns( allSites );
		var weekEnd = Today.AddDays( 7 );

		var sitePage = Area.IndexModel.PageName;
		var sites = await db.Sites.AsNoTracking()
			.OrderBy( s => s.Id )
			.Select( s => new SiteRow( s.Code, s.Name, sitePage ) )
			.ToListAsync();

		Sites = [ .. new[] { new SiteRow( AdminSite.Club, AdminSite.ClubName, Area.IndexModel.PageName ) }.Concat( sites ).Where( s => SiteSections.ForArea( s.Code, User ).Any() ) ];
		if ( !edits ) return;

		var checklists = new List<Maintenance.MaintenanceChecklist>();
		foreach ( var site in sites )
		{
			if ( await Maintenance.MaintenanceChecklist.LoadAsync( db, site.Code, null ) is { } checklist )
			{
				checklists.Add( checklist );
			}
		}

		Checklists = checklists;

		var starts = new List<Maintenance.NewSeasons>();
		foreach ( var site in allSites.Where( s => checklists.All( c => c.SiteCode != s.Code ) ).OrderBy( s => s.Id ) )
		{
			starts.Add( await Maintenance.NewSeasons.LoadAsync( db, site, Url.Page( "/Admin/Maintenance/Index", "Enter", new { site = site.Code } )!, Today ) );
		}

		Starts = starts;

		if ( checklists.Count > 0 )
		{
			var documents = await db.Documents.AsNoTracking().ToListAsync();
			Imports = [ .. checklists.Select( c => new Maintenance.BrochureImport( c, documents, allSites.Single( s => s.Code == c.SiteCode ).BrochureDocumentId, System.IO.File.Exists( drafts.ProcessedPath( c.SiteCode ) ) || System.IO.File.Exists( drafts.AppliedPath( c.SiteCode ) ) ) ) ];
		}

		var updates = await db.Updates.AsNoTracking()
			.Where( u => ( u.ShowUntil == null || u.ShowUntil >= Today ) )
			.OrderBy( u => u.Sort )
			.ToListAsync();

		LiveNow = [ .. updates.Where( u => u.ShowFrom == null || u.ShowFrom <= Today ) ];
		EndingThisWeek = [ .. LiveNow.Where( u => u.ShowUntil <= weekEnd ).OrderBy( u => u.ShowUntil ) ];
		Scheduled = [ .. updates.Where( u => u.ShowFrom > Today ).OrderBy( u => u.ShowFrom ) ];
	}
}
