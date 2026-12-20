using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Courts;

namespace Rtc.Web.Pages.Admin.Programs;

public sealed class IndexModel( RtcDbContext db, TimeProvider time ) : PageModel
{
	public const string Title = "Programs";

	/// <summary>The site's Program Details: the dates every program's key facts use.</summary>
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
	public sealed record ProgramRow( int Id, string Name, bool Enabled, bool Complete, string Cost, string Sessions, IReadOnlyList<string> Warnings, IReadOnlyList<ScheduleOption> Schedules, IReadOnlyList<DataValues.UseLocation> UsedIn );
	/// <param name="Sessions">Every session, past ones marked Complete; one with a null index for a schedule without sessions.</param>
	public sealed record ScheduleOption( string Key, string Name, IReadOnlyList<SessionOption> Sessions );
	/// <param name="Index">The session's place in its schedule's list; null for a schedule without sessions, which picks From and Through.</param>
	/// <param name="Dates">"Sep 8 - Oct 31, Nov 3-21"; null for a schedule without sessions.</param>
	/// <param name="Choices">The levels and special days with class times in the schedule; empty for a complete session.</param>
	/// <param name="Complete">Every date range ended before today.</param>
	public sealed record SessionOption( int? Index, string Name, IReadOnlyList<ChoiceOption> Choices, bool Complete = false );
	/// <param name="Name">The level, or a special day's label; null for the weekly classes of a one-level program.</param>
	/// <param name="First">The first class date, for a schedule without sessions; null for a session.</param>
	public sealed record ChoiceOption( string LevelKey, string? SpecialKey, string? Name, string? DisabledReason, DateOnly? First = null );
	public sealed record DayCourts( DayOfWeek Day, int[] Courts );
	/// <param name="Session">The picked session's index in its schedule; null for a schedule without sessions.</param>
	public sealed record AutoScheduleInput( int ProgramId, string ScheduleKey, string LevelKey, DayCourts[]? Courts, DateOnly? First, DateOnly? Last, bool Confirmed,
		string? SpecialKey = null, int? Session = null );
	/// <param name="Days">"Monday", "Mon, Wed".</param>
	/// <param name="Hours">One line per class time, "4:00-5:30pm".</param>
	public sealed record ScheduleHours( string Days, DayOfWeek[] Weekdays, string[] Hours );
	public sealed record ScheduleSummary( string[] Dates, string? Skips, IReadOnlyList<ScheduleHours> Hours, int Count );
	/// <param name="Date">The day's first class date.</param>
	/// <param name="From">The preview's first minute of the day.</param>
	/// <param name="Blocked">Why a court can't take this day's classes, by court number.</param>
	/// <param name="Classes">The first class date's class times, drawn as pending chips on the picked courts.</param>
	public sealed record ScheduleDay( DayOfWeek Day, DateOnly Date, string ClassTimes, CourtSchedule.View? Schedule, int From, int Until, IReadOnlyDictionary<int, string> Blocked,
		IReadOnlyList<ClassSlot> Classes );
	/// <param name="Start">Minutes after midnight.</param>
	/// <param name="Times">"4:00-5:30pm".</param>
	public sealed record ClassSlot( int Start, int End, string Times );
	public sealed record ScheduleAvailability( string? Message, ScheduleSummary? Summary = null, IReadOnlyList<ScheduleDay>? Days = null );
	/// <param name="Session">Null for a schedule without sessions.</param>
	/// <param name="Bookings">Each future booking, "Thu, Dec 3, 2026, 9:30am-11am, Court 902".</param>
	public sealed record BookedChoice( string ScheduleKey, int? Session, string LevelKey, string? SpecialKey, string[] Bookings );
	public const string AutoScheduleModalId = "program-schedule-session";
	public const string BookedModalId = "program-schedule-booked";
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

		if ( !SaveChanges.Any( db ) )
		{
			TempData[ "Message" ] = SaveChanges.NothingChanged;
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
		if ( await ScheduleTargetAsync( input.ProgramId, input.ScheduleKey, input.LevelKey, input.SpecialKey ) is not { } target ) return NotFound();
		var (program, schedule, choice) = target;
		var courts = input.Courts?.GroupBy( c => c.Day ).ToDictionary( g => g.Key, g => g.SelectMany( c => c.Courts ?? [] ).ToArray() );
		var result = await AutoSchedule.RunAsync( db, program, schedule, choice, input.Session, courts, input.First, input.Last, input.Confirmed,
			User.FindFirstValue( ClaimTypes.Email )!, BookingAudits.Account( User ), ClubTime.Now( time ) );
		return new JsonResult( new { result.Booked, result.Conflicts, result.Error, result.RequiresConfirmation } );
	}

	/// <returns>Every upcoming session and level of the program that Schedule Session refuses because it has future bookings.</returns>
	public async Task<IActionResult> OnGetScheduleBookedAsync( int programId )
	{
		if ( !User.MakesBookings() ) return StatusCode( StatusCodes.Status403Forbidden );
		if ( await Listed( AdminSite.FromRoute( HttpContext )! ).AsNoTracking().SingleOrDefaultAsync( p => p.Id == programId ) is not { } program ) return NotFound();
		var now = ClubTime.Now( time );
		var today = DateOnly.FromDateTime( now );
		var range = await AutoSchedule.DefaultRangeAsync( db, program.SiteId, today );
		var bookings = await AutoSchedule.LoadBookingsAsync( AutoSchedule.ClassBookings( db, program.SiteId ).Where( b => b.Date >= today ), programId );
		var booked = from week in AutoSchedule.Weeks( program )
			from choice in AutoSchedule.Choices( program, week.Schedule )
			where week.Blocks.Any( choice.Is ) || week.Ungrouped.Any( choice.Is )
			let sessions = week.Schedule.Sessions.Count == 0
				? [ ( Index: (int?)null, Session: AutoSchedule.Sessions( week.Schedule, AutoSchedule.FirstClassDate( week, choice, range, now ), range.Last )[ 0 ] ) ]
				: AutoSchedule.UpcomingSessions( week.Schedule, today ).Select( s => ( Index: (int?)s.Index, s.Session ) ).ToList()
			from session in sessions
			let list = AutoSchedule.Booked( program, week.Schedule, choice, session.Session, today, bookings )
			where list.Count > 0
			select new BookedChoice( week.Schedule.Key, session.Index, choice.Level.Key, choice.SpecialKey, [ .. list.Select( AutoSchedule.Describe ) ] );
		return new JsonResult( booked.ToList() );
	}

	/// <param name="session">The picked session's index in its schedule; null for a schedule without sessions, which uses <paramref name="first"/> and <paramref name="last"/>.</param>
	public async Task<IActionResult> OnGetScheduleAvailabilityAsync( int programId, string scheduleKey, string levelKey, string? specialKey, int? session, DateOnly? first, DateOnly? last )
	{
		if ( !User.MakesBookings() ) return StatusCode( StatusCodes.Status403Forbidden );
		if ( !ModelState.IsValid ) return BadRequest();
		if ( InDraft ) return Availability( new( LeaveDraftToSchedule ) );
		if ( await ScheduleTargetAsync( programId, scheduleKey, levelKey, specialKey ) is not { } target ) return NotFound();
		var (program, schedule, choice) = target;
		var now = ClubTime.Now( time );
		var today = DateOnly.FromDateTime( now );
		if ( await AutoSchedule.RangeErrorAsync( db, program, schedule, today, first, last ) is { } error ) return Availability( new( error ) );
		if ( AutoSchedule.Session( schedule, session, first, last, today ) is not { } picked ) return Availability( new( "This session has ended." ) );

		var week = AutoSchedule.Weeks( program ).Single( w => w.Schedule.Key == schedule.Key );
		var plan = AutoSchedule.BuildPlan( week, choice, [ picked ], now );
		var summary = SummarizeSchedule( week, choice, picked, plan.Dates.Count );
		if ( plan.Error is { } planError ) return Availability( new( planError, summary ) );

		var activeCourts = await db.Courts.Where( c => c.SiteId == program.SiteId && c.Active ).Select( c => c.Number ).ToListAsync();
		var problems = await AutoSchedule.CourtProblemsAsync( db, program.Site, plan, activeCourts );
		var days = new List<ScheduleDay>();
		foreach ( var day in AutoSchedule.Days( plan ) )
		{
			var date = plan.Dates.First( o => o.Time.Day == day ).Date;
			var times = plan.Dates.Where( o => o.Date == date ).Select( o => o.Time ).ToArray();
			var preview = await CourtSchedule.PreviewAsync( db, program.Site, await CourtDay.LoadAsync( db, program.Site, date ) );
			days.Add( new ScheduleDay( day, date, string.Join( ", ", times.Select( AutoSchedule.Range ) ), preview,
				(int)times.Min( t => t.Start ).ToTimeSpan().TotalMinutes - 60, (int)times.Max( t => t.End ).ToTimeSpan().TotalMinutes + 60, problems[ day ],
				[ .. times.Select( t => new ClassSlot( (int)t.Start.ToTimeSpan().TotalMinutes, (int)t.End.ToTimeSpan().TotalMinutes, AutoSchedule.Range( t ) ) ) ] ) );
		}
		return Availability( new( null, summary, days ) );

		PartialViewResult Availability( ScheduleAvailability model ) => Partial( "_AutoScheduleAvailability", model );
	}

	private static ScheduleSummary SummarizeSchedule( AutoSchedule.ScheduleWeek week, AutoSchedule.Choice choice, ProgramSession session, int count )
	{
		var hours = week.Blocks.Where( choice.Is ).GroupBy( b => b.Time.Day )
			.OrderBy( g => AutoSchedule.Weekday( g.Key ) )
			.Select( g => new ScheduleHours( g.Key.ToString(), [ g.Key ], g.OrderBy( b => b.Time.Start ).Select( Hours ).ToArray() ) )
			.ToArray();
		return new( [ .. session.Ranges.OrderBy( r => r.First ).Select( Rtc.Web.Pages.Programs.Sessions.Range ) ], Rtc.Web.Pages.Programs.Sessions.SkipLabel( session ),
			hours, count );

		static string Hours( AutoSchedule.WeeklyBlock block ) =>
			Rtc.Web.Pages.Programs.ClassTimes.Span( block.Time.Start, block.Time.End ) + ( block.CourtDisplay is { } display ? $" ({display})" : "" );
	}

	/// <returns>One item per schedule, then one per session and one per level under it, each step left out when it has a single item.</returns>
	public static IEnumerable<RowMenu.Submenu> ScheduleMenu( ProgramRow program, bool inDraft )
	{
		const string icon = "rtc-i-calendar";
		if ( program.Schedules.Count == 0 ) return [];
		if ( inDraft ) return [ new( "Schedule Session (Leave Draft mode)", icon, [], Disabled: true ) ];

		return program.Schedules.Select( schedule =>
		{
			var label = program.Schedules.Count == 1 ? "Schedule Session" : $"Schedule {schedule.Name} Session";
			if ( schedule.Sessions.All( s => s.Complete ) ) return new RowMenu.Submenu( $"{label} (Complete)", icon, [], Disabled: true );
			if ( schedule.Sessions is [ { Choices: [ var only ] } single ] ) return new RowMenu.Submenu( label, icon, [], Dialog: Dialog( schedule, single, only, null ) );

			var note = schedule.Sessions.SelectMany( s => s.Choices ).Select( c => c.DisabledReason ).Distinct().Take( 2 ).ToArray() is [ { } reason ] ? reason : null;
			IReadOnlyList<RowMenu.SubmenuItem> items = schedule.Sessions is [ var session ] ? Choices( schedule, session, note )
				: [ .. schedule.Sessions.Select( session => session.Complete ? new RowMenu.SubmenuItem( $"{session.Name} (Complete)", Disabled: true )
					: session.Choices is [ var one ] ? new RowMenu.SubmenuItem( session.Name, Dialog: Dialog( schedule, session, one, note ) )
					: new RowMenu.SubmenuItem( session.Name, Items: Choices( schedule, session, note ) ) ) ];
			return new RowMenu.Submenu( label, icon, items, Note: note );
		} );

		IReadOnlyList<RowMenu.SubmenuItem> Choices( ScheduleOption schedule, SessionOption session, string? note ) =>
			[ .. session.Choices.Select( choice => new RowMenu.SubmenuItem( choice.Name ?? "Weekly Classes", Dialog: Dialog( schedule, session, choice, note ) ) ) ];

		RowMenu.SubmenuDialog Dialog( ScheduleOption schedule, SessionOption session, ChoiceOption choice, string? note )
		{
			var title = new[] { program.Schedules.Count > 1 ? schedule.Name : null, session.Index is null ? null : session.Name, session.Choices.Count > 1 ? choice.Name ?? "Weekly Classes" : choice.Name };
			return new RowMenu.SubmenuDialog( AutoScheduleModalId, JsonSerializer.Serialize( new
			{
				programId = program.Id, scheduleKey = schedule.Key, session = session.Index, levelKey = choice.LevelKey, specialKey = choice.SpecialKey,
				programName = program.Name, title = string.Join( " / ", title.OfType<string>() ), first = choice.First?.ToString( "yyyy-MM-dd" )
			} ), Disabled: choice.DisabledReason is not null, DisabledReason: choice.DisabledReason == note ? null : choice.DisabledReason );
		}
	}

	private async Task<(SiteProgram Program, ProgramSchedule Schedule, AutoSchedule.Choice Choice)?> ScheduleTargetAsync( int programId, string scheduleKey, string levelKey, string? specialKey )
	{
		if ( await Listed( AdminSite.FromRoute( HttpContext )! ).AsNoTracking().Include( p => p.Site ).SingleOrDefaultAsync( p => p.Id == programId ) is not { } program
			|| program.Schedules.FirstOrDefault( s => s.Key == scheduleKey ) is not { } schedule
			|| AutoSchedule.Choices( program, schedule ).FirstOrDefault( c => c.Level.Key == levelKey && c.SpecialKey == specialKey ) is not { } choice ) return null;
		return ( program, schedule, choice );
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
		await db.SaveChangesAsync();

		TempData[ "Message" ] = $"Deleted {program.Name}.";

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
			.ToListAsync();
		var canBook = User.MakesBookings();
		var now = ClubTime.Now( time );
		ILookup<int, AutoSchedule.ClassBooking>? bookings = null;
		if ( canBook )
		{
			AutoScheduleToday = DateOnly.FromDateTime( now );
			AutoScheduleCourts = await db.Courts.Where( c => c.SiteId == site.Id && c.Active ).OrderBy( c => c.Number ).Select( c => c.Number ).ToListAsync();
			var range = await AutoSchedule.DefaultRangeAsync( db, site.Id, AutoScheduleToday );
			AutoScheduleFirst = range.First;
			AutoScheduleLast = range.Last;
			bookings = ( await AutoSchedule.LoadBookingsAsync( AutoSchedule.ClassBookings( db, site.Id ).Where( b => b.Date >= AutoScheduleToday ) ) ).ToLookup( b => b.ProgramId );
		}

		uses = await DataValues.LoadUsesAsync( db );
		Groups =
		[
			.. Enum.GetValues<ProgramGroup>()
				.Select( g => ( g, (IReadOnlyList<ProgramRow>)[ .. programs.Where( p => p.Group == g ).Select( program =>
				{
					var (options, warn) = Scheduling( program );
					var warnings = ProgramChecks.Warnings( program );
					if ( warn )
					{
						warnings = [ .. warnings, "Schedule Session is disabled for some classes because their levels don't form a continuous block starting and ending on the hour or half-hour. Contact support for more information." ];
					}
					return new ProgramRow( program.Id, program.Name, program.Active, ProgramChecks.IsComplete( program ), ProgramCost.Line( program ), SessionsText( program ),
						warnings, options, DataValues.UsedUnder( uses, DataValues.ProgramPrefix( SiteCode, program.Key ) ) );
				} ) ] ) )
				.Where( g => g.Item2.Count > 0 )
		];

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
			return ( [ .. from week in weeks
				let choices = AutoSchedule.Choices( program, week.Schedule ).Where( c => week.Blocks.Any( c.Is ) || week.Ungrouped.Any( c.Is ) ).ToList()
				where choices.Count > 0
				select ScheduleChoices( program, week, choices, now ) ],
				AutoSchedule.HasUnbookedUnalignedStart( weeks, program.Levels.Count == 1, AutoScheduleFirst, AutoScheduleLast, now, existing ) );
		}
	}

	private ScheduleOption ScheduleChoices( SiteProgram program, AutoSchedule.ScheduleWeek week, IReadOnlyList<AutoSchedule.Choice> choices, DateTime now )
	{
		var schedule = week.Schedule;
		var sessions = schedule.Sessions.Count == 0
			? [ Session( null, AutoSchedule.Sessions( schedule, AutoScheduleFirst, AutoScheduleLast )[ 0 ] ) ]
			: schedule.Sessions.Select( ( session, index ) => session.Ranges.Any( r => r.Last >= AutoScheduleToday )
				? Session( index, session ) : new SessionOption( index, session.Name, [], Complete: true ) ).ToList();
		return new( schedule.Key, schedule.Name, sessions );

		SessionOption Session( int? index, ProgramSession session ) => new( index, session.Name, [ .. choices.Select( choice =>
		{
			var plan = AutoSchedule.BuildPlan( week, choice, [ session ], now );
			return new ChoiceOption( choice.Level.Key, choice.SpecialKey, ChoiceName( program, week, choice ),
				index is null && plan.Error == AutoSchedule.NoUpcomingClasses ? null : plan.Error,
				index is not null ? null : plan.Dates is [ var firstClass, .. ] ? firstClass.Date : AutoScheduleFirst );
		} ) ] );
	}

	private static string? ChoiceName( SiteProgram program, AutoSchedule.ScheduleWeek week, AutoSchedule.Choice choice )
	{
		var levelName = string.Join( " + ", week.Blocks.Where( choice.Is ).SelectMany( b => b.Classes.Skip( 1 ) ).Select( c => c.Level.Name ).Prepend( choice.Level.Name ).Distinct() );
		return choice.Special is not { } special ? program.Levels.Count == 1 ? null : levelName
			: special.Cells.Count( c => c.Times.Count > 0 ) > 1 ? $"{special.Label} - {levelName}" : special.Label;
	}

	private IQueryable<SiteProgram> Listed( string siteCode ) =>
		db.SitePrograms.Where( p => p.Site.Code == siteCode && !p.IsDeleted );
}
