using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Admin.Maintenance;

/// <summary>Handlers only: entering and leaving a site's Seasonal Maintenance Mode, and ticking its checklist.</summary>
public sealed class IndexModel( RtcDbContext db, TimeProvider time, BrochureDrafts drafts ) : PageModel
{
	public sealed record CheckInput( string Page, bool Done );

	public const string NotAllDone = "Tick every checklist item before applying.";

	public IActionResult OnGet() => NotFound();

	public async Task<IActionResult> OnPostEnterAsync()
	{
		var site = await LoadSiteAsync();

		if ( site.MaintenanceStartedAt is null )
		{
			await drafts.CreateAsync( site.Code );
			site.MaintenanceStartedAt = ClubTime.Now( time );
			await db.MaintenanceChecks.Where( c => c.SiteId == site.Id ).ExecuteDeleteAsync();
			await db.SaveChangesAsync();
		}

		TempData[ "Message" ] = $"{site.Name} is in Seasonal Maintenance Mode. Its Checklist is on the {site.Name} dashboard.";

		return RedirectToPage( "/Admin/Index" );
	}

	/// <param name="apply">True for Apply, which needs every checklist item ticked; false for Discard.</param>
	public async Task<IActionResult> OnPostLeaveAsync( bool apply )
	{
		var site = await LoadSiteAsync();

		if ( site.MaintenanceStartedAt is null ) return RedirectToPage( "/Admin/Index" );

		if ( apply && await MaintenanceChecklist.LoadAsync( db, site.Code, null ) is { AllDone: false } )
		{
			TempData[ "Error" ] = NotAllDone;
			return RedirectToPage( "/Admin/Index" );
		}

		if ( apply )
		{
			try
			{
				var changes = await drafts.ApplyAsync( site.Code );
				TempData[ "Message" ] = changes.Count == 0
					? $"{site.Name} left Seasonal Maintenance Mode. The draft had no changes."
					: $"{site.Name}'s changes are live: {string.Join( "; ", changes.Select( c => $"{c.Label} {c.Text}" ) )}.";
			}
			catch ( InvalidOperationException ex )
			{
				TempData[ "Error" ] = $"Couldn't apply {site.Name}'s changes, so nothing changed. {ex.Message} Ask Terry.";
			}

			return RedirectToPage( "/Admin/Index" );
		}

		site.MaintenanceStartedAt = null;
		await db.MaintenanceChecks.Where( c => c.SiteId == site.Id ).ExecuteDeleteAsync();
		await db.SaveChangesAsync();
		drafts.Discard( site.Code );

		TempData[ "Message" ] = $"{site.Name} left Seasonal Maintenance Mode. Its changes were discarded.";

		return RedirectToPage( "/Admin/Index" );
	}

	/// <returns>For the leave dialog: the draft's changes, one line per table, and the live texts and code using values it removes or renames.</returns>
	public async Task<IActionResult> OnGetChangesAsync()
	{
		var site = await LoadSiteAsync();
		if ( site.MaintenanceStartedAt is null || !drafts.Exists( site.Code ) ) return NotFound();

		var changes = await drafts.ChangesAsync( site.Code );
		var broken = await FindBrokenAsync( site.Code );

		return new JsonResult( new
		{
			tables = changes.Select( c => new { label = c.Label, text = c.Text } ),
			broken = broken.Select( l => new { title = l.Title, isCode = l.IsCode, tokens = l.Tokens.Select( t => new { name = t.Name, newName = t.NewName } ) } )
		} );
	}

	/// <returns>For the AI Brochure Import dialog: the rules built from the site's draft rows, as a Markdown file to download.</returns>
	public async Task<IActionResult> OnGetRulesAsync()
	{
		var site = await LoadSiteAsync();
		if ( site.MaintenanceStartedAt is null || !drafts.Exists( site.Code ) ) return NotFound();

		await using var draft = drafts.OpenDraft( site.Code );
		var rules = await BrochurePrompt.BuildAsync( draft, site.Code );

		return File( System.Text.Encoding.UTF8.GetBytes( rules ), "text/markdown", BrochurePrompt.RulesFileName( site.Code ) );
	}

	/// <returns>The broken-token list as a Markdown checklist to download.</returns>
	public async Task<IActionResult> OnGetChecklistAsync()
	{
		var site = await LoadSiteAsync();
		if ( site.MaintenanceStartedAt is null || !drafts.Exists( site.Code ) ) return NotFound();

		var markdown = BrokenTokens.Checklist( site.Name, ClubTime.Today( time ), await FindBrokenAsync( site.Code ) );

		return File( System.Text.Encoding.UTF8.GetBytes( markdown ), "text/markdown", $"{site.Code}-draft-values-to-correct.md" );
	}

	private async Task<IReadOnlyList<BrokenTokens.Location>> FindBrokenAsync( string siteCode )
	{
		await using var draft = drafts.OpenDraft( siteCode );
		return await BrokenTokens.FindAsync( db, draft, siteCode );
	}

	public async Task<IActionResult> OnPostCheckAsync( [FromBody] CheckInput input )
	{
		var site = await LoadSiteAsync();
		var checklist = await MaintenanceChecklist.LoadAsync( db, site.Code, null );

		if ( checklist is null ) return new ConflictResult();
		if ( !checklist.Items.Any( i => i.Section.Page == input.Page ) ) return BadRequest();

		var check = await db.MaintenanceChecks.SingleOrDefaultAsync( c => c.SiteId == site.Id && c.Page == input.Page );

		if ( input.Done && check is null )
		{
			db.MaintenanceChecks.Add( new MaintenanceCheck { SiteId = site.Id, Page = input.Page, CheckedBy = User.FindFirstValue( ClaimTypes.Email )!, CheckedAt = ClubTime.Now( time ) } );
		}
		else if ( !input.Done && check is not null )
		{
			db.MaintenanceChecks.Remove( check );
		}

		await db.SaveChangesAsync();

		var done = await db.MaintenanceChecks.CountAsync( c => c.SiteId == site.Id );

		return new JsonResult( new { done, total = checklist.Items.Count } );
	}

	private async Task<Site> LoadSiteAsync()
	{
		var code = AdminSite.FromRoute( HttpContext );
		return await db.Sites.SingleAsync( s => s.Code == code );
	}
}
