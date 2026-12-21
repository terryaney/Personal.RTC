using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Rtc.Web.Pages.Admin.Maintenance;

/// <summary>Handlers only: entering and leaving a site's Seasonal Maintenance Mode, and ticking its checklist.</summary>
public sealed class IndexModel( RtcDbContext db, TimeProvider time, BrochureDrafts drafts, IOptionsMonitor<RtcOptions> staff ) : PageModel
{
	public sealed record CheckInput( string Page, bool Done );

	/// <param name="Json">The brochure results file's text, or the JSON pasted instead.</param>
	public sealed record ReadInput( string? Json );

	/// <param name="Apply">The ids of the ticked changes.</param>
	public sealed record ApplyInput( IReadOnlyList<string>? Apply );

	/// <summary>The AI's results last processed, kept until they're applied.</summary>
	private sealed record Processed( DateTime At, string By, string Json );

	public const string NotAllDone = "Tick every checklist item before applying.";

	public IActionResult OnGet() => NotFound();

	/// <param name="newSeasons">By the id of the ended season to copy: the copy's dates.</param>
	public async Task<IActionResult> OnPostEnterAsync( Dictionary<int, NewSeasons.Input>? newSeasons )
	{
		var site = await LoadSiteAsync();
		var added = new List<string>();

		if ( site.MaintenanceStartedAt is null )
		{
			newSeasons ??= [];
			var seasons = await db.SiteSeasons.AsNoTracking().Where( s => s.SiteId == site.Id ).ToListAsync();
			if ( NewSeasons.Problem( seasons, newSeasons ) is { } problem )
			{
				TempData[ "Error" ] = $"{site.Name} didn't start Seasonal Maintenance. {problem}";
				return RedirectToPage( "/Admin/Index" );
			}

			await drafts.CreateAsync( site.Code );

			if ( newSeasons.Count > 0 )
			{
				await using var draft = drafts.OpenDraft( site.Code );
				var ids = newSeasons.Keys.ToList();
				var hours = await draft.SeasonHours.AsNoTracking().Where( h => ids.Contains( h.SeasonId ) ).ToListAsync();

				foreach ( var source in seasons.Where( s => newSeasons.ContainsKey( s.Id ) ).OrderBy( s => newSeasons[ s.Id ].FirstDate ) )
				{
					var copy = new SiteSeason
					{
						SiteId = site.Id, Name = source.Name, Key = source.Key, BallMachineCount = source.BallMachineCount, Note = source.Note,
						FirstDate = newSeasons[ source.Id ].FirstDate!.Value, LastDate = newSeasons[ source.Id ].LastDate!.Value
					};
					draft.SiteSeasons.Add( copy );
					draft.SeasonHours.AddRange( hours.Where( h => h.SeasonId == source.Id ).Select( h => new SeasonHours { Season = copy, Weekday = h.Weekday, Opens = h.Opens, Closes = h.Closes } ) );
					added.Add( $"{copy.Name} ({copy.FirstDate:MMM d, yyyy}-{copy.LastDate:MMM d, yyyy})" );
				}

				await draft.SaveChangesAsync();
			}

			site.MaintenanceStartedAt = ClubTime.Now( time );
			await db.MaintenanceChecks.Where( c => c.SiteId == site.Id ).ExecuteDeleteAsync();
			await db.SaveChangesAsync();
		}

		TempData[ "Message" ] = added.Count == 0
			? $"{site.Name} is in Seasonal Maintenance Mode. Its Checklist is on the {site.Name} dashboard."
			: $"{site.Name} is in Seasonal Maintenance Mode with new seasons: {string.Join( "; ", added )}. Its Checklist is on the {site.Name} dashboard.";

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

	/// <returns>For the leave dialog: the draft's changes, one line per table, the live texts and code using values it removes or renames, and the drop-in programs it changes that still have classes booked.</returns>
	public async Task<IActionResult> OnGetChangesAsync()
	{
		var site = await LoadSiteAsync();
		if ( site.MaintenanceStartedAt is null || !drafts.Exists( site.Code ) ) return NotFound();

		var changes = await drafts.ChangesAsync( site.Code );
		var broken = await FindBrokenAsync( site.Code );
		await using var draft = drafts.OpenDraft( site.Code );
		var dropIns = await DropInChanges.FindAsync( db, draft, site.Code, ClubTime.Today( time ) );

		return new JsonResult( new
		{
			tables = changes.Select( c => new { label = c.Label, text = c.Text } ),
			broken = broken.Select( l => new { title = l.Title, isCode = l.IsCode, tokens = l.Tokens.Select( t => new { name = t.Name, newName = t.NewName } ) } ),
			dropIns = dropIns.Select( d => new { name = d.Name, classes = d.Classes, changes = d.Changes } )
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

	/// <returns>For Confirm Changes: what the brochure results change in the draft, the AI-unsure reasons, what matched nothing and the AI's notes; the results are kept for Apply and Review.</returns>
	public async Task<IActionResult> OnPostReadAsync( [FromBody] ReadInput input )
	{
		var site = await LoadSiteAsync();
		if ( site.MaintenanceStartedAt is null || !drafts.Exists( site.Code ) ) return NotFound();
		if ( !TryParse( input.Json, out var file, out var error ) ) return BadRequest( new { error } );

		var processed = new Processed( ClubTime.Now( time ), StaffName(), input.Json! );
		await System.IO.File.WriteAllTextAsync( drafts.ProcessedPath( site.Code ), JsonSerializer.Serialize( processed ) );
		System.IO.File.Delete( drafts.AppliedPath( site.Code ) );

		await using var draft = drafts.OpenDraft( site.Code );
		var result = await BrochureChanges.CompareAsync( draft, site.Code, file );

		return new JsonResult( Review( result, result.Changes, false, processed.At, processed.By ) );
	}

	/// <returns>The review of the results last processed, compared with the draft as it is now, or of the last Apply; 404 when there's neither.</returns>
	public async Task<IActionResult> OnGetReviewAsync()
	{
		var site = await LoadSiteAsync();
		if ( site.MaintenanceStartedAt is null || !drafts.Exists( site.Code ) ) return NotFound();

		var review = await LoadReviewAsync( site.Code );
		return review is null ? NotFound() : new JsonResult( review );
	}

	/// <summary>Compares the processed results with the draft again and saves the ticked changes to it; the review of what was saved replaces the processed results.</summary>
	public async Task<IActionResult> OnPostImportAsync( [FromBody] ApplyInput input )
	{
		var site = await LoadSiteAsync();
		if ( site.MaintenanceStartedAt is null || !drafts.Exists( site.Code ) ) return NotFound();
		if ( await LoadProcessedAsync( site.Code ) is not { } processed || !TryParse( processed.Json, out var file, out _ ) )
		{
			return new ConflictObjectResult( new { error = "These results aren't waiting to be applied any more. Process them again." } );
		}

		var ticked = ( input.Apply ?? [] ).ToHashSet();
		var now = ClubTime.Now( time );

		await using var draft = drafts.OpenDraft( site.Code );
		var result = await BrochureChanges.CompareAsync( draft, site.Code, file );
		IReadOnlyList<BrochureChanges.Change> applied;

		try
		{
			applied = await result.ApplyAsync( draft, ticked );
		}
		catch ( DbUpdateException )
		{
			return new ConflictObjectResult( new { error = "Couldn't save the changes, so nothing changed. A new name may match another row's; check the names and process the results again." } );
		}

		var review = Review( result, applied, true, now, StaffName() );
		await System.IO.File.WriteAllTextAsync( drafts.AppliedPath( site.Code ), review.ToJson() );
		System.IO.File.Delete( drafts.ProcessedPath( site.Code ) );

		return new JsonResult( new { review, missed = ticked.Count - applied.Count } );
	}

	/// <returns>What the review's results couldn't import, as a Markdown file.</returns>
	public async Task<IActionResult> OnGetNotImportedAsync() =>
		await ReviewFileAsync( BrochureReport.NotImported, BrochureReport.NotImportedFileName );

	/// <returns>The AI's notes on the review's results, as a Markdown file.</returns>
	public async Task<IActionResult> OnGetNotesAsync() =>
		await ReviewFileAsync( BrochureReport.Notes, BrochureReport.NotesFileName );

	private async Task<IActionResult> ReviewFileAsync( Func<BrochureReview, string> markdown, Func<string, string> fileName )
	{
		var site = await LoadSiteAsync();
		if ( site.MaintenanceStartedAt is null || !drafts.Exists( site.Code ) ) return NotFound();

		var review = await LoadReviewAsync( site.Code );
		return review is null ? NotFound() : File( System.Text.Encoding.UTF8.GetBytes( markdown( review ) ), "text/markdown", fileName( site.Code ) );
	}

	private async Task<BrochureReview?> LoadReviewAsync( string siteCode )
	{
		if ( await LoadProcessedAsync( siteCode ) is { } processed && TryParse( processed.Json, out var file, out _ ) )
		{
			await using var draft = drafts.OpenDraft( siteCode );
			var result = await BrochureChanges.CompareAsync( draft, siteCode, file );
			return Review( result, result.Changes, false, processed.At, processed.By );
		}

		var applied = drafts.AppliedPath( siteCode );
		return System.IO.File.Exists( applied ) ? BrochureReview.Parse( await System.IO.File.ReadAllTextAsync( applied ) ) : null;
	}

	private async Task<Processed?> LoadProcessedAsync( string siteCode )
	{
		var path = drafts.ProcessedPath( siteCode );
		return System.IO.File.Exists( path ) ? JsonSerializer.Deserialize<Processed>( await System.IO.File.ReadAllTextAsync( path ) ) : null;
	}

	private BrochureReview Review( BrochureChanges result, IReadOnlyList<BrochureChanges.Change> changes, bool applied, DateTime at, string by ) =>
		BrochureReview.From( result, changes, applied, at, by, e => Url.Page( e.Page, new { site = AdminSite.FromRoute( HttpContext ), id = e.Id, groupId = e.GroupId } )! );

	private string StaffName()
	{
		var email = User.FindFirstValue( ClaimTypes.Email )!;
		return staff.CurrentValue.Staff.FirstOrDefault( s => string.Equals( s.Email, email, StringComparison.OrdinalIgnoreCase ) )?.Name ?? email;
	}

	private static bool TryParse( string? json, [System.Diagnostics.CodeAnalysis.NotNullWhen( true )] out BrochureFile? file, out string? error )
	{
		file = null;
		error = null;

		if ( string.IsNullOrWhiteSpace( json ) )
		{
			error = "There's no file or JSON to read.";
			return false;
		}

		try
		{
			file = BrochureFile.Parse( json );
			return true;
		}
		catch ( JsonException ex )
		{
			error = $"This isn't the JSON the rules ask for, so nothing was read. {ex.Message}";
			return false;
		}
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