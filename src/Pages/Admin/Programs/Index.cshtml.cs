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
	/// <param name="Skips">"Skips Nov 23-28, Dec 21 - Jan 2" across every session; null with none.</param>
	/// <param name="NotHeld">"Session 2: No 3.0+ class on Wednesday 7:00-8:30pm" for each class a session that hasn't ended doesn't hold.</param>
	public sealed record ProgramRow( int Id, string Name, bool Enabled, bool Complete, string Cost, string Sessions, string? Skips, IReadOnlyList<string> NotHeld, IReadOnlyList<string> Warnings, IReadOnlyList<ScheduleOption> Schedules, IReadOnlyList<DataValues.UseLocation> UsedIn );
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
	/// <param name="Start">Minutes after midnight; null applies the courts to every class time that day.</param>
	public sealed record DayCourts( DayOfWeek Day, int[] Courts, int? Start = null, int? End = null, MoveCourts[]? Moves = null );
	/// <param name="At">Minutes after midnight the class switches to <paramref name="Courts"/>.</param>
	public sealed record MoveCourts( int At, int[] Courts );
	/// <param name="Start">Minutes after midnight.</param>
	/// <param name="Why">"booked", or "closed" for a Closed booking.</param>
	public sealed record BusyTime( int Start, int End, string Why );
	/// <param name="Session">The picked session's index in its schedule; null for a schedule without sessions.</param>
	public sealed record AutoScheduleInput( int ProgramId, string ScheduleKey, string LevelKey, DayCourts[]? Courts, DateOnly? First, DateOnly? Last, bool Confirmed,
		string? SpecialKey = null, int? Session = null );
	/// <param name="Slot">The class time's <see cref="AutoSchedule.SlotKey"/>.</param>
	/// <param name="Hours">"4:00-5:30pm", with any Court Display line.</param>
	public sealed record ScheduleHours( string Day, string Slot, string Hours, bool NotHeld );
	public sealed record ScheduleSummary( string[] Dates, string? Skips, IReadOnlyList<ScheduleHours> Hours, int Count );
	/// <param name="Key">The class time's <see cref="AutoSchedule.SlotKey"/>.</param>
	/// <param name="Name">"Monday", or "Monday 8:00-9:00pm" when the day has more than one class time.</param>
	/// <param name="Start">Minutes after midnight.</param>
	/// <param name="Date">The class time's first class date.</param>
	/// <param name="From">The preview's first minute of the day.</param>
	/// <param name="Blocked">Why a court can't take this whole class time, by court number.</param>
	/// <param name="Closed">The site's reason when it isn't open for the class time; null when it is.</param>
	/// <param name="Busy">Each court's other bookings in the class time, for courts that join or leave with a move.</param>
	/// <param name="Classes">The first class date's class times, drawn as pending chips on each one's picked courts.</param>
	/// <param name="Defaults">The courts at the start of the latest earlier class at this weekday and time; empty when there is none.</param>
	/// <param name="DefaultMoves">That class's moves.</param>
	public sealed record ScheduleDay( string Key, DayOfWeek Day, string Name, int Start, int End, DateOnly Date, string ClassTimes, CourtSchedule.View? Schedule, int From, int Until,
		IReadOnlyDictionary<int, string> Blocked, string? Closed, IReadOnlyDictionary<int, BusyTime[]> Busy, IReadOnlyList<ClassSlot> Classes, int[] Defaults,
		IReadOnlyList<MoveCourts> DefaultMoves );
	/// <param name="Start">Minutes after midnight.</param>
	/// <param name="Times">"4:00-5:30pm".</param>
	/// <param name="Key">The class time's <see cref="AutoSchedule.SlotKey"/>.</param>
	public sealed record ClassSlot( int Start, int End, string Times, string Key );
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
		var courts = input.Courts?.Select( c => new AutoSchedule.SlotCourts( c.Day, Time( c.Start ), Time( c.End ), c.Courts ?? [],
			c.Moves?.Select( m => new AutoSchedule.SlotMove( m.At, m.Courts ?? [] ) ).ToList() ) ).ToList();
		var result = await AutoSchedule.RunAsync( db, program, schedule, choice, input.Session, courts, input.First, input.Last, input.Confirmed,
			User.FindFirstValue( ClaimTypes.Email )!, BookingAudits.Account( User ), ClubTime.Now( time ) );
		return new JsonResult( new { result.Booked, result.Conflicts, result.Error, result.RequiresConfirmation } );

		static TimeOnly? Time( int? minutes ) => minutes is >= 0 and < 24 * 60 ? TimeOnly.FromTimeSpan( TimeSpan.FromMinutes( minutes.Value ) ) : null;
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
		var firstClass = plan.Dates[ 0 ].Date;
		var earlier = await AutoSchedule.LoadBookingsAsync( AutoSchedule.ClassBookings( db, program.SiteId )
			.Where( b => b.Date < firstClass && b.Date >= firstClass.AddYears( -1 ) ), program.Id );
		var previews = new Dictionary<DateOnly, CourtSchedule.View?>();
		var days = new List<ScheduleDay>();
		foreach ( var slot in AutoSchedule.Slots( plan ) )
		{
			var date = AutoSchedule.FirstDate( plan, slot );
			var times = plan.Dates.Where( o => o.Date == date ).Select( o => o.Time ).ToArray();
			if ( !previews.TryGetValue( date, out var preview ) )
			{
				previews[ date ] = preview = await CourtSchedule.PreviewAsync( db, program.Site, await CourtDay.LoadAsync( db, program.Site, date ) );
			}
			var previous = AutoSchedule.PreviousCourts( program, schedule, choice, slot, date, earlier )
				.Select( s => new MoveCourts( s.Start, [ .. s.Courts.Where( activeCourts.Contains ) ] ) ).ToList();
			var slotProblems = problems[ slot ];
			var (start, end) = ( Minutes( slot.Start ), Minutes( slot.End ) );
			var blocked = activeCourts.Select( c => ( Court: c, Why: slotProblems.Why( c, start, end ) ) ).Where( c => c.Why is not null ).ToDictionary( c => c.Court, c => c.Why! );
			var busy = slotProblems.Busy.ToDictionary( b => b.Key, b => b.Value.Select( t => new BusyTime( t.Start, t.End, t.Why ) ).ToArray() );
			days.Add( new ScheduleDay( AutoSchedule.SlotKey( slot ), slot.Day, AutoSchedule.SlotName( plan, slot ), start, end, date,
				string.Join( ", ", times.Select( AutoSchedule.Range ) ), preview, times.Min( t => Minutes( t.Start ) ) - 60, times.Max( t => Minutes( t.End ) ) + 60, blocked,
				slotProblems.NotOpen, busy, [ .. times.Select( t => new ClassSlot( Minutes( t.Start ), Minutes( t.End ), AutoSchedule.Range( t ), AutoSchedule.SlotKey( t ) ) ) ],
				previous.FirstOrDefault()?.Courts ?? [], [ .. previous.Skip( 1 ) ] ) );
		}
		return Availability( new( null, summary, days ) );

		PartialViewResult Availability( ScheduleAvailability model ) => Partial( "_AutoScheduleAvailability", model );
		static int Minutes( TimeOnly time ) => time.Hour * 60 + time.Minute;
	}

	private static ScheduleSummary SummarizeSchedule( AutoSchedule.ScheduleWeek week, AutoSchedule.Choice choice, ProgramSession session, int count )
	{
		var hours = week.Blocks.Where( choice.Is )
			.OrderBy( b => AutoSchedule.Weekday( b.Time.Day ) ).ThenBy( b => b.Time.Start ).ThenBy( b => b.Time.End )
			.Select( b => new ScheduleHours( b.Time.Day.ToString(), AutoSchedule.SlotKey( b.Time ), Hours( b ),
				!b.Classes[ 0 ].HeldIn( session ) ) )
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

	/// <param name="seasons">The site's seasons that haven't ended, in date order; a schedule with no sessions runs in all of them.</param>
	/// <returns>"7 · Aug 31, 2026 - May 22, 2027", "3 schedules · …", "All Season · Sep 1, 2026 - May 31, 2027" or "All Seasons · Jun 1, 2027 - Aug 31, 2027, Sep 1, 2027 - May 31, 2028".</returns>
	public static string SessionsText( SiteProgram program, IReadOnlyList<DateRange> seasons )
	{
		var sessions = program.Schedules.SelectMany( s => s.Sessions ).ToList();
		var allSeason = program.Schedules.Any( s => s.Sessions.Count == 0 );
		var dates = sessions.SelectMany( s => s.Ranges ).Concat( allSeason ? seasons : [] ).SelectMany( r => new[] { r.First, r.Last } ).Order().ToList();
		var span = dates.Count == 0 ? "" : Span( dates[ 0 ], dates[ ^1 ] );

		if ( program.Schedules.Count > 1 ) return span.Length == 0 ? $"{program.Schedules.Count} schedules" : $"{program.Schedules.Count} schedules · {span}";

		if ( sessions.Count > 0 ) return $"{sessions.Count} · {span}";
		var label = seasons.Count > 1 ? "All Seasons" : "All Season";
		return seasons.Count == 0 ? label : $"{label} · {string.Join( ", ", seasons.Select( s => Span( s.First, s.Last ) ) )}";

		static string Span( DateOnly first, DateOnly last ) => $"{first:MMM d, yyyy} - {last:MMM d, yyyy}";
	}

	public static string? SkipsText( SiteProgram program ) =>
		Rtc.Web.Pages.Programs.Sessions.SkipLabel( new ProgramSession { Name = "", Skips =[ .. program.Schedules.SelectMany( s => s.Sessions ).SelectMany( s => s.Skips ).DistinctBy( r => ( r.First, r.Last ) ) ] } );

	public static IReadOnlyList<string> NotHeldText( SiteProgram program, DateOnly today ) =>
		[ .. from schedule in program.Schedules
			from session in schedule.Sessions.Where( s => s.Ranges.Any( r => r.Last >= today ) )
			from line in Rtc.Web.Pages.Programs.Sessions.NotHeldLines( program, schedule, session )
			select $"{session.Name}: {line}" ];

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
		var today = DateOnly.FromDateTime( now );
		var seasons = ( await db.SiteSeasons.AsNoTracking().Where( s => s.SiteId == site.Id && s.LastDate >= today ).OrderBy( s => s.FirstDate )
			.Select( s => new { s.FirstDate, s.LastDate } ).ToListAsync() ).Select( s => new DateRange { First = s.FirstDate, Last = s.LastDate } ).ToList();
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
					return new ProgramRow( program.Id, program.Name, program.Active, ProgramChecks.IsComplete( program ), ProgramCost.Line( program ), SessionsText( program, seasons ), SkipsText( program ), NotHeldText( program, today ),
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
