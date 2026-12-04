using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Admin.History;

namespace Rtc.Web.Pages.Admin.Programs;

public sealed class IndexModel( RtcDbContext db, TimeProvider time ) : PageModel
{
	public const string Title = "Programs";

	/// <summary>The site's Program Details: the dates every program's key facts use.</summary>
	[EditsTable( nameof( Site ) )]
	public sealed class ProgramDetailsInput
	{
		private const string Date = "Enter a date, or leave it blank.";
		public const string ClosesRule = "Enter a date on or after Registration Opens, or leave it blank.";

		[Rule( Date ), Display( Name = "Programs Start" )]
		public DateOnly? ProgramsStart { get; set; }

		[Rule( Date ), Display( Name = "Registration Opens" )]
		public DateOnly? RegistrationOpens { get; set; }

		[Rule( ClosesRule ), Display( Name = "Registration Closes" )]
		public DateOnly? RegistrationCloses { get; set; }
	}

	/// <param name="Cost">The key facts' Cost line; empty with no price.</param>
	/// <param name="Sessions">"7 · Aug 31, 2026 - May 22, 2027", or "3 schedules · …".</param>
	/// <param name="Warnings">The callout under the row: what keeps it incomplete, and schedules with no class times.</param>
	public sealed record ProgramRow( int Id, string Name, bool Enabled, bool Complete, string Cost, string Sessions, IReadOnlyList<string> Warnings, DateTime? LastChangedAt,
		string? LastChangedBy, IReadOnlyList<ScheduleOption> Schedules );
	public sealed record ScheduleOption( string Key, string Name, bool HasSessions, bool HasHours, bool CanRetry );
	public sealed record AutoScheduleInput( int ProgramId, string ScheduleKey, int[]? Courts, DateOnly? First, DateOnly? Last, bool Retry, bool Confirmed );
	public const string AutoScheduleModalId = "program-auto-schedule";

	[BindProperty]
	public ProgramDetailsInput Input { get; set; } = new();

	public string SiteCode { get; private set; } = "";

	public IReadOnlyList<(ProgramGroup Group, IReadOnlyList<ProgramRow> Rows)> Groups { get; private set; } = [];

	public DataKeyUsage Usage { get; private set; } = new( Title, [] );
	public IReadOnlyList<int> AutoScheduleCourts { get; private set; } = [];
	public DateOnly AutoScheduleToday { get; private set; }
	public DateOnly AutoScheduleFirst { get; private set; }
	public DateOnly AutoScheduleLast { get; private set; }

	private IReadOnlyList<DataValues.Use> uses = [];

	/// <param name="field">The site value's last name part, e.g. "registration-opens".</param>
	public UsageChip FieldUsage( string field ) => UsageChip.Value( field, uses, [ $"{SiteCode}.site.{field}" ] );

	public async Task OnGetAsync()
	{
		var site = await LoadAsync();
		Input = new ProgramDetailsInput
		{
			ProgramsStart = site.ProgramsStart,
			RegistrationOpens = site.RegistrationOpens,
			RegistrationCloses = site.RegistrationCloses
		};
	}

	public async Task<IActionResult> OnPostAsync()
	{
		var site = await LoadAsync();

		if ( Input.RegistrationOpens > Input.RegistrationCloses )
		{
			ModelState.AddModelError( $"{nameof( Input )}.{nameof( Input.RegistrationCloses )}", ProgramDetailsInput.ClosesRule );
		}

		if ( !ModelState.IsValid ) return Page();

		site.ProgramsStart = Input.ProgramsStart;
		site.RegistrationOpens = Input.RegistrationOpens;
		site.RegistrationCloses = Input.RegistrationCloses;

		if ( !ContentHistoryWriter.AddChanges( db, site, Title, null, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ) ) )
		{
			TempData[ "Message" ] = ContentHistoryWriter.NothingChanged;
			return RedirectToPage();
		}

		await db.SaveChangesAsync();

		TempData[ "Message" ] = $"Saved the {site.Name} program details.";

		return RedirectToPage();
	}

	public async Task<IActionResult> OnPostSortAsync( ProgramGroup group, [FromBody] int[] ids )
	{
		var programs = await Listed( AdminSite.FromRoute( HttpContext )! ).Where( p => p.Group == group ).ToListAsync();

		if ( !RowOrder.Apply( programs, ids, p => p.Id, ( p, sort ) => p.Sort = sort ) )
		{
			TempData[ "Error" ] = RowOrder.StaleMessage;
			return StatusCode( StatusCodes.Status409Conflict );
		}

		await db.SaveChangesAsync();
		return new NoContentResult();
	}

	public async Task<IActionResult> OnPostAutoScheduleAsync( [FromBody] AutoScheduleInput? input )
	{
		if ( !User.MakesBookings() ) return StatusCode( StatusCodes.Status403Forbidden );
		if ( input is null || !ModelState.IsValid ) return BadRequest();
		var siteCode = AdminSite.FromRoute( HttpContext )!;
		if ( await Listed( siteCode ).Include( p => p.Site ).SingleOrDefaultAsync( p => p.Id == input.ProgramId ) is not { } program
			|| program.Schedules.FirstOrDefault( s => s.Key == input.ScheduleKey ) is not { } schedule ) return NotFound();
		var now = ClubTime.Now( time );
		var result = await AutoSchedule.RunAsync( db, program, schedule, input.Courts, input.First, input.Last, input.Retry, input.Confirmed, User.FindFirstValue( ClaimTypes.Email )!, now );
		var retryKeys = await AutoSchedule.RetryKeysAsync( db, program.SiteId, now, program.Id );
		return new JsonResult( new { result.Booked, result.Conflicts, result.Error, result.RequiresConfirmation, canRetry = retryKeys.Contains( ( program.Id, schedule.Key ) ) } );
	}

	public static RowMenu.Submenu ScheduleMenu( ProgramRow program, bool retry ) => new( retry ? "Retry..." : "Schedule...", retry ? "admin-i-clock" : "admin-i-calendar",
		[ .. program.Schedules.Select( schedule => new RowMenu.SubmenuItem( schedule.Name, Dialog: new RowMenu.SubmenuDialog( AutoScheduleModalId,
			JsonSerializer.Serialize( new { programId = program.Id, scheduleKey = schedule.Key, programName = program.Name, scheduleName = schedule.Name, hasSessions = schedule.HasSessions, retry } ),
			Hidden: retry && !schedule.CanRetry, DisabledTip: !retry && !schedule.HasHours ? "Add weekly hours first." : null ) ) ) ],
		Hidden: retry && !program.Schedules.Any( s => s.CanRetry ) );

	/// <param name="ids">The target group's order with the program in it, from a drag; empty from the row menu, which puts it last.</param>
	public async Task<IActionResult> OnPostMoveAsync( int id, ProgramGroup group, int[] ids )
	{
		SiteCode = AdminSite.FromRoute( HttpContext )!;
		if ( await Listed( SiteCode ).SingleOrDefaultAsync( p => p.Id == id ) is not { } program ) return NotFound();
		if ( program.Group == group ) return RedirectToPage( new { site = SiteCode } );

		var from = program.Group;
		var target = await Listed( SiteCode ).Where( p => p.Group == group ).OrderBy( p => p.Sort ).ThenBy( p => p.Id ).ToListAsync();
		program.Group = group;

		if ( ids.Length == 0 || !RowOrder.Apply( [ .. target, program ], ids, p => p.Id, ( p, sort ) => p.Sort = sort ) )
		{
			program.Sort = ( target.Count == 0 ? 0 : target.Max( p => p.Sort ) ) + 1;
		}

		ContentHistoryWriter.AddChanges( db, program, Title, program.Name, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ) );
		await db.SaveChangesAsync();

		TempData[ "Message" ] = $"Moved {program.Name} from {from} Programs to {group} Programs.";

		return RedirectToPage( new { site = SiteCode } );
	}

	public async Task<IActionResult> OnPostEnabledAsync( int id )
	{
		SiteCode = AdminSite.FromRoute( HttpContext )!;
		if ( await Listed( SiteCode ).SingleOrDefaultAsync( p => p.Id == id ) is not { } program ) return NotFound();

		if ( !program.Active && !ProgramChecks.IsComplete( program ) )
		{
			TempData[ "Error" ] = $"{program.Name} can't be enabled until it has {string.Join( " and ", ProgramChecks.Missing( program ) )}.";
			return RedirectToPage( new { site = SiteCode } );
		}

		program.Active = !program.Active;
		ContentHistoryWriter.AddChanges( db, program, Title, program.Name, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ) );
		await db.SaveChangesAsync();

		TempData[ "Message" ] = program.Active
			? $"{program.Name} is enabled: it shows on the public site."
			: $"{program.Name} is disabled: it's hidden from the public site until it's enabled again.";

		return RedirectToPage( new { site = SiteCode } );
	}

	public async Task<IActionResult> OnPostDeleteAsync( int id )
	{
		SiteCode = AdminSite.FromRoute( HttpContext )!;
		if ( await Listed( SiteCode ).SingleOrDefaultAsync( p => p.Id == id ) is not { } program ) return NotFound();

		program.IsDeleted = true;
		ContentHistoryWriter.AddChanges( db, program, Title, program.Name, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ), HistoryAction.Deleted );
		await db.SaveChangesAsync();

		TempData[ "Message" ] = $"Deleted {program.Name}. View History can restore it.";

		return RedirectToPage( new { site = SiteCode } );
	}

	/// <returns>"7 · Aug 31, 2026 - May 22, 2027", "3 schedules · …", or "No sessions".</returns>
	public static string SessionsText( SiteProgram program )
	{
		var sessions = program.Schedules.SelectMany( s => s.Sessions ).ToList();
		var dates = sessions.SelectMany( s => s.Ranges ).SelectMany( r => new[] { r.First, r.Last } ).Order().ToList();
		var span = dates.Count == 0 ? "" : $"{dates[ 0 ]:MMM d, yyyy} - {dates[ ^1 ]:MMM d, yyyy}";

		if ( program.Schedules.Count > 1 ) return span.Length == 0 ? $"{program.Schedules.Count} schedules" : $"{program.Schedules.Count} schedules · {span}";

		return sessions.Count == 0 ? "No sessions" : $"{sessions.Count} · {span}";
	}

	/// <returns>The tracked site, with the programs list and the Program Details' usage loaded.</returns>
	private async Task<Site> LoadAsync()
	{
		SiteCode = AdminSite.FromRoute( HttpContext )!;
		var site = await db.Sites.SingleAsync( s => s.Code == SiteCode );

		var programs = await Listed( SiteCode )
			.AsNoTracking()
			.OrderBy( p => p.Sort ).ThenBy( p => p.Id )
			.Select( p => new
			{
				Program = p,
				Last = db.ContentHistory
					.Where( h => h.TableName == nameof( SiteProgram ) && h.RowId == p.Id )
					.OrderByDescending( h => h.ChangedAt )
					.Select( h => new { h.ChangedAt, h.ChangedBy } )
					.FirstOrDefault()
			} )
			.ToListAsync();
		var retryKeys = new HashSet<(int ProgramId, string ScheduleKey)>();
		var canBook = User.MakesBookings();
		if ( canBook )
		{
			var now = ClubTime.Now( time );
			AutoScheduleToday = DateOnly.FromDateTime( now );
			AutoScheduleCourts = await db.Courts.Where( c => c.SiteId == site.Id && c.Active ).OrderBy( c => c.Number ).Select( c => c.Number ).ToListAsync();
			var season = await db.SiteSeasons.AsNoTracking().Where( s => s.SiteId == site.Id && s.LastDate >= AutoScheduleToday )
				.OrderBy( s => s.FirstDate ).FirstOrDefaultAsync();
			AutoScheduleFirst = season is not null && season.FirstDate > AutoScheduleToday ? season.FirstDate : AutoScheduleToday;
			AutoScheduleLast = season?.LastDate ?? AutoScheduleFirst;
			retryKeys = await AutoSchedule.RetryKeysAsync( db, site.Id, now );
		}

		Groups =
		[
			.. Enum.GetValues<ProgramGroup>()
				.Select( g => ( g, (IReadOnlyList<ProgramRow>)[ .. programs.Where( p => p.Program.Group == g ).Select( p => new ProgramRow(
					p.Program.Id, p.Program.Name, p.Program.Active, ProgramChecks.IsComplete( p.Program ), ProgramCost.Line( p.Program ), SessionsText( p.Program ), ProgramChecks.Warnings( p.Program ), p.Last?.ChangedAt, p.Last?.ChangedBy,
					ScheduleOptions( p.Program )
				) ) ] ) )
				.Where( g => g.Item2.Count > 0 )
		];

		uses = await DataValues.LoadUsesAsync( db );
		Usage = await DataKeyUsage.LoadAsync( db, uses, Title,
			[ $"{SiteCode}.site.programs-start", $"{SiteCode}.site.registration-opens", $"{SiteCode}.site.registration-closes" ],
			Request.PathBase
		);

		return site;

		IReadOnlyList<ScheduleOption> ScheduleOptions( SiteProgram program ) => !canBook ? [] : program.Schedules.Count == 0 ? [ new( "", "Default", false, false, false ) ]
			: [ .. program.Schedules.Select( s => new ScheduleOption( s.Key, s.Name == "Default Schedule" ? "Default" : s.Name, s.Sessions.Count > 0,
				ProgramChecks.HasClassTimes( s ), retryKeys.Contains( ( program.Id, s.Key ) ) ) ) ];
	}

	private IQueryable<SiteProgram> Listed( string siteCode ) =>
		db.SitePrograms.Where( p => p.Site.Code == siteCode && !p.IsDeleted );
}
