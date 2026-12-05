using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Admin.History;
using Rtc.Web.Pages.Courts;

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
	/// <param name="ItemName">The menu item under its schedule's heading: the level, or a special day's label; null for the schedule's dates alone.</param>
	public sealed record ScheduleOption( string Key, string LevelKey, string? SpecialKey, string Name, string ScheduleName, string? ItemName, string Status,
		string? DisabledReason, bool HasSessions, DateOnly? StartsOn );
	public sealed record AutoScheduleInput( int ProgramId, string ScheduleKey, string LevelKey, int[]? Courts, DateOnly? First, DateOnly? Last, bool Confirmed, string? SpecialKey = null,
		DateOnly? StartsOn = null );
	public sealed record ScheduleSession( string Name, string[] Dates, string? Skips );
	public sealed record ScheduleSummary( ScheduleSession[] Sessions, string[] Times, int Count );
	public sealed record ScheduleAvailability( DateOnly? Date, string? ClassTimes, CourtSchedule.View? Schedule, int[] Courts, string? Message = null,
		ScheduleSummary? Summary = null, int From = 0, int Until = 0, bool SaveStartOnly = false );
	public const string AutoScheduleModalId = "program-auto-schedule";
	private const string LeaveDraftToSchedule = "Leave Seasonal Maintenance Mode to schedule classes.";

	[BindProperty]
	public ProgramDetailsInput Input { get; set; } = new();

	public string SiteCode { get; private set; } = "";

	public IReadOnlyList<(ProgramGroup Group, IReadOnlyList<ProgramRow> Rows)> Groups { get; private set; } = [];

	public DataKeyUsage Usage { get; private set; } = new( Title, [] );
	public IReadOnlyList<int> AutoScheduleCourts { get; private set; } = [];
	public DateOnly AutoScheduleToday { get; private set; }
	public DateOnly AutoScheduleFirst { get; private set; }
	public DateOnly AutoScheduleLast { get; private set; }

	// Apply and Discard lose a draft's bookings, so nothing may be auto scheduled while the site has one.
	public bool InDraft => db.DraftSite is not null;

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
		if ( InDraft ) return new JsonResult( new { Error = LeaveDraftToSchedule } );
		if ( await ScheduleTargetAsync( input.ProgramId, input.ScheduleKey, input.LevelKey, input.SpecialKey, input.StartsOn ) is not { } target ) return NotFound();
		var (program, schedule, choice) = target;
		var result = await AutoSchedule.RunAsync( db, program, schedule, choice, input.Courts, input.First, input.Last, input.Confirmed,
			User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ) );
		var status = result.State?.ToString();
		return new JsonResult( new { result.Booked, result.Conflicts, result.Error, result.RequiresConfirmation, status, statusLabel = ScheduleStatusLabel( status ) } );
	}

	public async Task<IActionResult> OnGetScheduleAvailabilityAsync( int programId, string scheduleKey, string levelKey, string? specialKey, DateOnly? first, DateOnly? last,
		DateOnly? startsOn )
	{
		if ( !User.MakesBookings() ) return StatusCode( StatusCodes.Status403Forbidden );
		if ( !ModelState.IsValid ) return BadRequest();
		if ( InDraft ) return Partial( "_AutoScheduleAvailability", new ScheduleAvailability( null, null, null, [], LeaveDraftToSchedule ) );
		if ( await ScheduleTargetAsync( programId, scheduleKey, levelKey, specialKey, startsOn ) is not { } target ) return NotFound();
		var (program, schedule, choice) = target;
		var now = ClubTime.Now( time );
		var today = DateOnly.FromDateTime( now );
		if ( await AutoSchedule.RangeErrorAsync( db, program, schedule, today, first, last ) is { } error )
			return Partial( "_AutoScheduleAvailability", new ScheduleAvailability( null, null, null, [], error ) );

		var bookings = await AutoSchedule.LoadBookingsAsync( AutoSchedule.ClassBookings( db, program.SiteId ), programId );
		var series = AutoSchedule.ForChoice( program, schedule, choice, await AutoSchedule.UpcomingSeries( db, program.SiteId, today )
			.AsNoTracking().Where( s => s.SiteProgramId == programId ).OrderBy( s => s.Id ).ToListAsync() ).ToList();
		var weeks = AutoSchedule.Weeks( program );
		var week = weeks.Single( w => w.Schedule.Key == schedule.Key );
		var plan = AutoSchedule.BuildPlan( weeks, week, choice, first, last, now, bookings, series );
		var summary = SummarizeSchedule( week, choice, first, last, plan.Missing.Count );
		if ( plan.Missing.FirstOrDefault() is not { } next )
		{
			var saved = choice.Starting( await db.SpecialDayStarts.AsNoTracking().Where( s => s.SiteProgramId == programId ).ToListAsync() );
			return Partial( "_AutoScheduleAvailability", new ScheduleAvailability( null, null, null, [], plan.Error ?? "All classes on these dates are scheduled.", summary,
				SaveStartOnly: plan.Error is null && saved.StartsOn != choice.StartsOn ) );
		}

		var day = await CourtDay.LoadAsync( db, program.Site, next.Date );
		var courts = AutoSchedule.SuggestedCourts( weeks, week, choice, next, bookings, series ).Intersect( day.Courts ).ToArray();
		var times = plan.Missing.Where( o => o.Date == next.Date ).Select( o => o.Time ).ToArray();
		var classTimes = string.Join( ", ", times.Select( AutoSchedule.Range ) );
		var preview = await CourtSchedule.PreviewAsync( db, program.Site, day );
		return Partial( "_AutoScheduleAvailability", new ScheduleAvailability( next.Date, classTimes, preview, courts, Summary: summary,
			From: (int)times.Min( t => t.Start ).ToTimeSpan().TotalMinutes - 60, Until: (int)times.Max( t => t.End ).ToTimeSpan().TotalMinutes + 60 ) );
	}

	private static ScheduleSummary SummarizeSchedule( AutoSchedule.ScheduleWeek week, AutoSchedule.Choice choice, DateOnly? first, DateOnly? last, int count )
	{
		var schedule = week.Schedule;
		var sessions = schedule.Sessions.Count > 0 ? schedule.Sessions
			: [ new ProgramSession { Name = schedule.Name, Ranges = [ new DateRange { First = first!.Value, Last = last!.Value } ] } ];
		var rows = sessions.Where( s => s.Ranges.Count > 0 ).Select( s => new ScheduleSession( s.Name,
			[ .. s.Ranges.OrderBy( r => r.First ).Select( Rtc.Web.Pages.Programs.Sessions.Range ) ], Rtc.Web.Pages.Programs.Sessions.SkipLabel( s ) ) ).ToArray();
		var times = week.Blocks.Where( choice.Is ).OrderBy( b => ( (int)b.Time.Day + 6 ) % 7 ).ThenBy( b => b.Time.Start )
			.GroupBy( b => ( b.Time.Start, b.Time.End, Display: b.CourtDisplay ) )
			.Select( g => $"{HoursRow.NameOf( g.Select( b => b.Time.Day ) )} {AutoSchedule.Range( g.First().Time )}{( g.Key.Display is { } display ? $" ({display})" : "" )}" )
			.ToArray();
		return new( rows, times, count );
	}

	public static RowMenu.Submenu ScheduleMenu( ProgramRow program, bool inDraft )
	{
		if ( inDraft ) return new( "Schedule (Leave Draft mode)", "admin-i-calendar", [], Disabled: true );

		var complete = program.Schedules.All( s => s.Status == nameof( AutoSchedule.Status.Complete ) );
		var note = program.Schedules.Select( s => s.DisabledReason ).Distinct().Take( 2 ).ToArray() is [var onlyReason] ? onlyReason : null;
		var schedules = program.Schedules.GroupBy( s => s.Key ).ToList();
		var showHeadings = schedules.Count > 1;
		return new( complete ? "Schedule (Complete)" : "Schedule", "admin-i-calendar",
			[ .. schedules.SelectMany( ( schedule, scheduleIndex ) => schedule.Select( ( choice, choiceIndex ) =>
				Item( choice, scheduleIndex > 0 && choiceIndex == 0, showHeadings && choiceIndex == 0 ? choice.ScheduleName : null ) ) ) ],
			Disabled: complete, Note: note );

		RowMenu.SubmenuItem Item( ScheduleOption choice, bool divider, string? heading )
		{
			var menuLabel = showHeadings ? choice.ItemName ?? "Dates" : choice.Name;
			var statusLabel = ScheduleStatusLabel( choice.Status );
			return new( statusLabel is null ? menuLabel : $"{menuLabel} ({statusLabel})",
				Dialog: new RowMenu.SubmenuDialog( AutoScheduleModalId, JsonSerializer.Serialize( new
				{
					programId = program.Id, scheduleKey = choice.Key, levelKey = choice.LevelKey, specialKey = choice.SpecialKey, programName = program.Name,
					scheduleName = choice.Name, menuLabel, hasSessions = choice.HasSessions, startsOn = choice.StartsOn
				} ), Disabled: choice.DisabledReason is not null || choice.Status == nameof( AutoSchedule.Status.Complete ),
					DisabledReason: choice.DisabledReason == note ? null : choice.DisabledReason ),
				DividerBefore: divider, Heading: heading );
		}
	}

	private static string? ScheduleStatusLabel( string? status ) => status switch
	{
		nameof( AutoSchedule.Status.Remaining ) => "Remaining",
		nameof( AutoSchedule.Status.PreviouslySkipped ) => "Previously Skipped",
		nameof( AutoSchedule.Status.Complete ) => "Complete",
		_ => null
	};

	/// <param name="startsOn">The dialog's Start Date; ignored for a regular class.</param>
	private async Task<(SiteProgram Program, ProgramSchedule Schedule, AutoSchedule.Choice Choice)?> ScheduleTargetAsync( int programId, string scheduleKey, string levelKey, string? specialKey,
		DateOnly? startsOn )
	{
		if ( await Listed( AdminSite.FromRoute( HttpContext )! ).AsNoTracking().Include( p => p.Site ).SingleOrDefaultAsync( p => p.Id == programId ) is not { } program
			|| program.Schedules.FirstOrDefault( s => s.Key == scheduleKey ) is not { } schedule
			|| AutoSchedule.Choices( program, schedule ).FirstOrDefault( c => c.Level.Key == levelKey && c.SpecialKey == specialKey ) is not { } choice ) return null;
		return ( program, schedule, choice with { StartsOn = choice.Special is null ? null : startsOn } );
	}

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
		var canBook = User.MakesBookings();
		var now = ClubTime.Now( time );
		ILookup<int, AutoSchedule.ClassBooking>? bookings = null;
		ILookup<int, BookingSeries>? series = null;
		ILookup<int, SpecialDayStart>? starts = null;
		if ( canBook )
		{
			AutoScheduleToday = DateOnly.FromDateTime( now );
			AutoScheduleCourts = await db.Courts.Where( c => c.SiteId == site.Id && c.Active ).OrderBy( c => c.Number ).Select( c => c.Number ).ToListAsync();
			var range = await AutoSchedule.DefaultRangeAsync( db, site.Id, AutoScheduleToday );
			AutoScheduleFirst = range.First;
			AutoScheduleLast = range.Last;
			bookings = ( await AutoSchedule.LoadBookingsAsync( AutoSchedule.ClassBookings( db, site.Id ).Where( b => b.Date >= AutoScheduleToday ) ) ).ToLookup( b => b.ProgramId );
			series = ( await AutoSchedule.UpcomingSeries( db, site.Id, AutoScheduleToday ).AsNoTracking().ToListAsync() ).ToLookup( s => s.SiteProgramId!.Value );
			starts = ( await db.SpecialDayStarts.AsNoTracking().Where( s => s.SiteProgram.SiteId == site.Id ).ToListAsync() ).ToLookup( s => s.SiteProgramId );
		}

		Groups =
		[
			.. Enum.GetValues<ProgramGroup>()
				.Select( g => ( g, (IReadOnlyList<ProgramRow>)[ .. programs.Where( p => p.Program.Group == g ).Select( p =>
				{
					var program = p.Program;
					var (options, warn) = Scheduling( program );
					var warnings = ProgramChecks.Warnings( program );
					if ( warn )
					{
						warnings = [ .. warnings, "Auto Scheduling is disabled for some classes because their levels don't form a continuous block starting and ending on the hour or half-hour. Contact support for more information." ];
					}
					return new ProgramRow( program.Id, program.Name, program.Active, ProgramChecks.IsComplete( program ), ProgramCost.Line( program ), SessionsText( program ),
						warnings, p.Last?.ChangedAt, p.Last?.ChangedBy, options );
				} ) ] ) )
				.Where( g => g.Item2.Count > 0 )
		];

		uses = await DataValues.LoadUsesAsync( db );
		Usage = await DataKeyUsage.LoadAsync( db, uses, Title,
			[ $"{SiteCode}.site.programs-start", $"{SiteCode}.site.registration-opens", $"{SiteCode}.site.registration-closes" ],
			Request.PathBase
		);

		return site;

		(IReadOnlyList<ScheduleOption> Choices, bool Warn) Scheduling( SiteProgram program )
		{
			if ( !canBook ) return ( [], false );
			var weeks = AutoSchedule.Weeks( program );
			var existing = bookings![ program.Id ];
			var runs = series![ program.Id ];
			return ( [ .. from week in weeks
				from choice in AutoSchedule.Choices( program, week.Schedule )
				where week.Blocks.Any( choice.Is ) || week.Ungrouped.Any( choice.Is )
				select ScheduleChoice( program, weeks, week, choice.Starting( starts![ program.Id ] ), now, existing, runs ) ],
				AutoSchedule.HasUnbookedUnalignedStart( weeks, program.Levels.Count == 1, AutoScheduleFirst, AutoScheduleLast, now, existing ) );
		}
	}

	private ScheduleOption ScheduleChoice( SiteProgram program, IReadOnlyList<AutoSchedule.ScheduleWeek> weeks, AutoSchedule.ScheduleWeek week, AutoSchedule.Choice choice, DateTime now,
		IEnumerable<AutoSchedule.ClassBooking> bookings, IEnumerable<BookingSeries> series )
	{
		var schedule = week.Schedule;
		var level = choice.Level;
		var blocks = week.Blocks.Where( choice.Is ).ToList();
		var scheduleName = schedule.Name == "Default Schedule" ? "Default" : schedule.Name;
		var levelName = string.Join( " + ", blocks.SelectMany( b => b.Classes.Skip( 1 ) ).Select( c => c.Level.Name ).Prepend( level.Name ).Distinct() );
		var itemName = choice.Special is not { } special ? program.Levels.Count == 1 ? null : levelName
			: special.Cells.Count( c => c.Times.Count > 0 ) > 1 ? $"{special.Label} - {levelName}" : special.Label;
		var name = itemName is null ? scheduleName : program.Schedules.Count == 1 && scheduleName == "Default" ? itemName : $"{scheduleName} / {itemName}";
		var plan = AutoSchedule.BuildPlan( weeks, week, choice, AutoScheduleFirst, AutoScheduleLast, now, bookings, AutoSchedule.ForChoice( program, schedule, choice, series ) );
		var reason = schedule.Sessions.Count == 0 && plan.Error == AutoSchedule.NoUpcomingClasses ? null : plan.Error;
		return new( schedule.Key, level.Key, choice.SpecialKey, name, scheduleName, itemName,
			reason is null ? plan.Status.ToString() : "", reason, schedule.Sessions.Count > 0, choice.StartsOn );
	}

	private IQueryable<SiteProgram> Listed( string siteCode ) =>
		db.SitePrograms.Where( p => p.Site.Code == siteCode && !p.IsDeleted );
}
