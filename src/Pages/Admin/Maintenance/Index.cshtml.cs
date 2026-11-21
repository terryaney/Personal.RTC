using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Admin.Maintenance;

/// <summary>Handlers only: entering and leaving a site's Seasonal Maintenance Mode, and ticking its checklist.</summary>
public sealed class IndexModel( RtcDbContext db, TimeProvider time ) : PageModel
{
	public sealed record CheckInput( string Page, bool Done );

	public const string NotAllDone = "Tick every checklist item before applying.";

	public IActionResult OnGet() => NotFound();

	public async Task<IActionResult> OnPostEnterAsync()
	{
		var site = await LoadSiteAsync();

		if ( site.MaintenanceStartedAt is null )
		{
			site.MaintenanceStartedAt = ClubTime.Now( time );
			await db.MaintenanceChecks.Where( c => c.SiteId == site.Id ).ExecuteDeleteAsync();
			await db.SaveChangesAsync();
		}

		TempData[ "Message" ] = $"{site.Name} is in Seasonal Maintenance Mode. Its Checklist is on the dashboard and on each {site.Name} page.";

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

		site.MaintenanceStartedAt = null;
		await db.MaintenanceChecks.Where( c => c.SiteId == site.Id ).ExecuteDeleteAsync();
		await db.SaveChangesAsync();

		TempData[ "Message" ] = $"{site.Name} left Seasonal Maintenance Mode.";

		return RedirectToPage( "/Admin/Index" );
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
