using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Courts;
using Rtc.Web.Pages.Programs;
using static Rtc.Web.Pages.Admin.Forms.FormValues;

namespace Rtc.Web.Pages.Admin.Programs;

/// <summary>The program editor's Schedules step: every schedule's name, Take Note List and sessions, one picked at a time, saved together.</summary>
public sealed class SchedulesModel( RtcDbContext db, TimeProvider time ) : ProgramStepModel( db )
{
	public sealed class SchedulesInput
	{
		[Display( Name = "Schedules" )]
		public List<ScheduleInput> Schedules { get; set; } = [];
	}

	public sealed class ScheduleInput
	{
		public const string NameRule = "Enter 1 to 100 characters, not used by another of this program's schedules.";
		public const string SessionsRule = "Each session needs a name and dates, each date range at least two days (a skipped day can be one), no dates that overlap (within a session or across this schedule's sessions), and notes with only the values and formatting shown.";

		/// <summary>The schedule's position as saved; null for a schedule added on this page.</summary>
		public int? Index { get; set; }

		/// <summary>Staged for deletion with Delete Schedule; it goes, with its weekly hours, on Save.</summary>
		public bool Deleted { get; set; }

		[Rule( NameRule ), Display( Name = "Schedule Name" )]
		public string? Name { get; set; }

		[Rule( ProgramText.ListRule ), Display( Name = "Take Note List" )]
		public string? TakeNote { get; set; }

		[Rule( SessionsRule )]
		public List<SessionInput> Sessions { get; set; } = [];
	}

	/// <param name="State">"new", "edited" or "deleted" while staged; empty for a saved session left as it was.</param>
	/// <param name="Original">The saved session as JSON, for Undo; empty for a new one.</param>
	public sealed class SessionInput
	{
		public string? Name { get; set; }
		public List<DateRangeInput> Ranges { get; set; } = [];
		public List<DateRangeInput> Skips { get; set; } = [];
		/// <summary><see cref="SlotKey"/>s of the weekly classes the session doesn't hold.</summary>
		public List<string> NotHeld { get; set; } = [];
		public string? Notes { get; set; }
		public string? State { get; set; }
		public string? Original { get; set; }
	}

	public sealed class DateRangeInput
	{
		public DateOnly? First { get; set; }
		public DateOnly? Last { get; set; }
	}

	/// <param name="Index">The schedule's position in the posted list, or <c>__i__</c> in the template for one added on the page.</param>
	/// <param name="ProgramNotes">The program's own Take Note List, previewed before the schedule's.</param>
	public sealed record SchedulePane( string Index, ScheduleInput Input, StaffText.Result TakeNotePreview, bool Shown, string? ProgramNotes );

	public const string ListHelp = "Optional markdown list (<code>- Item</code>) appended to the program's notes for this schedule. See 'Formatting' for guidance.";

	[BindProperty]
	public SchedulesInput Input { get; set; } = new();

	public override Step CurrentStep => Step.Schedules;

	public IReadOnlyList<SchedulePane> Panes { get; private set; } = [];

	public async Task<IActionResult> OnGetAsync()
	{
		if ( await LoadAsync() is not { } program ) return NotFound();
		if ( program.Levels.Count == 0 ) return RedirectToPage( "/Admin/Programs/Levels", new { site = SiteCode, id = program.Id } );

		Input.Schedules = [ .. program.Schedules.Select( ( s, i ) => new ScheduleInput
		{
			Index = i,
			Name = s.Name,
			TakeNote = s.TakeNote,
			Sessions = [ .. s.Sessions.Select( x => new SessionInput
			{
				Name = x.Name,
				Ranges = [ .. x.Ranges.Select( r => new DateRangeInput { First = r.First, Last = r.Last } ) ],
				Skips = [ .. x.Skips.Select( r => new DateRangeInput { First = r.First, Last = r.Last } ) ],
				NotHeld = [ .. x.NotHeld.Select( SlotKey ) ],
				Notes = x.Notes,
				State = "",
				Original = JsonSerializer.Serialize( new { name = x.Name, ranges = x.Ranges, skips = x.Skips, notHeld = x.NotHeld.Select( SlotKey ), notes = x.Notes ?? "" }, JsonSerializerOptions.Web )
			} ) ]
		} ) ];

		NotHeldBookings = await NotHeldBookingsAsync( program );
		return PageWithForm();
	}

	/// <summary>Cancels the bookings left on classes a session no longer holds, from today on.</summary>
	public async Task<IActionResult> OnPostCancelNotHeldAsync()
	{
		if ( !User.MakesBookings() ) return Forbid();
		if ( await LoadAsync() is not { } program ) return NotFound();
		if ( Db.DraftSite is not null ) return BadRequest();

		var rows = await NotHeldBookingsAsync( program );
		var site = await Db.Sites.AsNoTracking().SingleAsync( s => s.Id == program.SiteId );
		var problems = 0;
		foreach ( var row in rows )
		{
			var deleted = await BookingSave.DeleteAsync( Db, site, row.Id, BookingRepeat.Scope.One, ChangedBy, ClubTime.Now( time ),
				User.IsInRole( nameof( StaffRole.Admin ) ), BookingAudits.Account( User ), "Class not held this session" );
			if ( deleted.Problem is not null ) problems++;
		}

		var cancelled = rows.Count - problems;
		TempData[ "Message" ] = $"Cancelled {cancelled} {( cancelled == 1 ? "booking" : "bookings" )}.";
		if ( problems > 0 ) TempData[ "Error" ] = $"{problems} couldn't be cancelled; they're still listed.";
		return RedirectToPage( new { site = SiteCode, id = program.Id } );
	}

	/// <param name="Text">"Wed, Jan 13, 2027, 3.0+ 7:00-8:30pm (Session 2)".</param>
	public sealed record NotHeldBooking( int Id, string Text );

	/// <summary>Bookings, today on, for a class the session on their date doesn't hold; empty in a draft.</summary>
	public IReadOnlyList<NotHeldBooking> NotHeldBookings { get; private set; } = [];

	/// <returns>"L2|3|19:00": the level, the weekday's number and the start; a special day's class leads with its key, "D5|L2|6|13:00".</returns>
	public static string SlotKey( ClassSlot slot ) => $"{( slot.SpecialKey is null ? "" : $"{slot.SpecialKey}|" )}{slot.LevelKey}|{(int)slot.Day}|{slot.Start:HH\\:mm}";

	private static ClassSlot? Slot( string key )
	{
		var parts = key.Split( '|' );
		if ( parts.Length is not ( 3 or 4 ) ) return null;

		var special = parts.Length == 4 ? parts[ 0 ] : null;
		return parts[ ^3.. ] is [ var level, var day, var start ] && int.TryParse( day, out var d ) && d is >= 0 and <= 6
			&& TimeOnly.TryParseExact( start, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var at )
			? new ClassSlot { SpecialKey = special, LevelKey = level, Day = (DayOfWeek)d, Start = at }
			: null;
	}

	/// <summary>A class in the Remove a Class picker.</summary>
	/// <param name="Item">"Adv Beginner · Wednesday · 5:00-6:00pm"; no level on a one-level program.</param>
	/// <param name="Note">The special day's label under the item; null for a weekly class.</param>
	/// <param name="Line">The row's "No Adv Beginner class on Wednesday 5:00-6:00pm".</param>
	public sealed record MenuClass( string Key, string Item, string? Note, string Line );

	/// <returns>The schedule's classes by level in program order, each level's weekly classes by day and start, then its special day classes.</returns>
	public static IEnumerable<MenuClass> MenuClasses( SiteProgram program, ProgramSchedule schedule ) =>
		Sessions.WeeklyClasses( program, schedule )
			.OrderBy( c => c.LevelIndex ).ThenBy( c => c.Special is not null )
			.Select( c =>
			{
				var level = program.Levels.Count == 1 ? null : program.Levels[ c.LevelIndex ].MediumName ?? program.Levels[ c.LevelIndex ].Name;
				return new MenuClass( SlotKey( c.Slot ), string.Join( " · ", new[] { level, c.Slot.Day.ToString(), c.Time }.OfType<string>() ), c.Special, c.NotHeldLine );
			} );
	private async Task<IReadOnlyList<NotHeldBooking>> NotHeldBookingsAsync( SiteProgram program )
	{
		if ( Db.DraftSite is not null || !program.Schedules.Any( s => s.Sessions.Any( x => x.NotHeld.Count > 0 ) ) ) return [];

		var today = ClubTime.Today( time );
		var bookings = await Db.Bookings.AsNoTracking()
			.Where( b => b.SiteProgramId == program.Id && b.Type == BookingType.Program && b.Date >= today )
			.OrderBy( b => b.Date ).ThenBy( b => b.Start )
			.Select( b => new { b.Id, b.Date, b.Start, b.End, b.ProgramScheduleKey, b.ProgramLevelKey, b.ProgramSpecialKey } )
			.ToListAsync();

		return [ .. from b in bookings
			let schedule = program.Schedules.FirstOrDefault( s => s.Key == b.ProgramScheduleKey || b.ProgramScheduleKey == null && program.Schedules.Count == 1 )
			let level = program.Levels.FirstOrDefault( l => l.Key == b.ProgramLevelKey || b.ProgramLevelKey == null && program.Levels.Count == 1 )
			where schedule is not null && level is not null
			let session = schedule.Sessions.FirstOrDefault( s => s.Ranges.Any( r => r.First <= b.Date && r.Last >= b.Date ) )
			where session is not null && !session.Holds( b.ProgramSpecialKey, level.Key, b.Date.DayOfWeek, b.Start )
			let special = b.ProgramSpecialKey is null ? null : schedule.Hours.FirstOrDefault( h => h.Key == b.ProgramSpecialKey )?.Label
			select new NotHeldBooking( b.Id, $"{b.Date:ddd, MMM d, yyyy}, {( program.Levels.Count == 1 ? "" : $"{level.MediumName ?? level.Name} " )}{( special is null ? "" : $"{special} " )}{ClassTimes.Span( b.Start, b.End )} ({session.Name})" ) ];
	}

	public async Task<IActionResult> OnPostAsync()
	{
		if ( await LoadAsync() is not { } program ) return NotFound();

		var saved = Input.Schedules.Where( s => s.Index is not null ).Select( s => s.Index!.Value ).Order().ToList();
		if ( !saved.SequenceEqual( Enumerable.Range( 0, program.Schedules.Count ) ) )
		{
			TempData[ "Error" ] = StaleSchedules;
			return RedirectToPage();
		}

		var kept = Input.Schedules.Where( s => !s.Deleted ).ToList();
		if ( kept.Count == 0 )
		{
			ModelState.AddModelError( "Input.Schedules", "Keep at least one schedule." );
		}

		var several = kept.Count > 1;
		var names = Input.Schedules.Select( s => s.Deleted ? null : s.Name?.Trim().ToLowerInvariant() ?? "" ).ToList();

		for ( var i = 0; i < Input.Schedules.Count; i++ )
		{
			var schedule = Input.Schedules[ i ];
			if ( schedule.Deleted ) continue;

			var name = names[ i ]!;
			if ( several && ( name.Length is 0 or > 100 || names.Count( n => n == name ) > 1 ) || name.Length > 100 )
			{
				AddError( $"Schedules[{i}].Name", ScheduleInput.NameRule );
			}

			var takeNote = Text( schedule.TakeNote );
			if ( !ProgramText.IsList( takeNote ) || Render( takeNote ).Blocks )
			{
				AddError( $"Schedules[{i}].TakeNote", ProgramText.ListRule );
			}

			var sessions = schedule.Sessions.Where( s => s.State != "deleted" ).ToList();
			if ( sessions.Any( s => string.IsNullOrWhiteSpace( s.Name ) || s.Name.Trim().Length > 100 || s.Ranges.Count == 0 || s.Ranges.Any( BadSpan ) || s.Skips.Any( BadRange )
				|| Overlap( s.Ranges ) || Overlap( s.Skips ) || Render( Text( s.Notes ) ).Blocks )
				|| Overlap( [ .. sessions.SelectMany( s => s.Ranges ) ] ) )
			{
				AddError( $"Schedules[{i}].Sessions", ScheduleInput.SessionsRule );
			}
		}

		if ( !ModelState.IsValid ) return PageWithForm();

		Apply( program, kept );

		await SaveAsync( program, $"Saved {program.Name}'s schedules." );

		return ( await NotHeldBookingsAsync( program ) ).Count > 0 ? RedirectToPage( new { site = SiteCode, id = program.Id } ) : Continue( program );
	}

	/// <summary>The program's public page with the schedules as the form now reads, leaving out a session with no name or dates yet; nothing is saved.</summary>
	public async Task<IActionResult> OnPostSitePreviewAsync( [FromServices] SiteValuesCache valuesCache, [FromServices] TimeProvider time )
	{
		if ( await LoadAsync() is not { } program ) return NotFound();

		var saved = Input.Schedules.Where( s => s.Index is not null ).Select( s => s.Index!.Value ).Order();
		var kept = Input.Schedules.Where( s => !s.Deleted ).ToList();
		if ( saved.SequenceEqual( Enumerable.Range( 0, program.Schedules.Count ) ) && kept.Count > 0 )
		{
			Apply( program, kept );
		}

		return await SitePreviewAsync( program, valuesCache, time );
	}

	/// <remarks>Drops a session with no name or no whole date range, and any part-entered range, which only a preview posts.</remarks>
	private static void Apply( SiteProgram program, IEnumerable<ScheduleInput> kept )
	{
		static List<DateRange> Ranges( IEnumerable<DateRangeInput> ranges ) =>
			[ .. ranges.Where( r => !BadRange( r ) ).Select( r => new DateRange { First = r.First!.Value, Last = r.Last!.Value } ).OrderBy( r => r.First ) ];

		program.Schedules = [ .. kept.Select( s =>
		{
			var saved = s.Index is { } at ? program.Schedules[ at ] : null;
			var classes = saved is null ? new HashSet<string>() : Sessions.WeeklyClasses( program, saved ).Select( c => SlotKey( c.Slot ) ).ToHashSet();
			return new ProgramSchedule
			{
				Key = saved?.Key ?? program.NewScheduleKey(),
				Name = Text( s.Name ) ?? saved?.Name ?? "Default Schedule",
				TakeNote = Text( s.TakeNote ),
				Sessions = [ .. s.Sessions.Where( x => x.State != "deleted" && !string.IsNullOrWhiteSpace( x.Name ) )
					.Select( x => new ProgramSession
					{
						Name = x.Name!.Trim(),
						Ranges = Ranges( x.Ranges ),
						Skips = Ranges( x.Skips ),
						NotHeld = [ .. x.NotHeld.Where( classes.Contains ).Distinct().Select( Slot ).OfType<ClassSlot>() ],
						Notes = Text( x.Notes )
					} )
					.Where( x => x.Ranges.Count > 0 )
					.OrderBy( x => x.Ranges[ 0 ].First ) ],
				Hours = saved?.Hours ?? []
			};
		} ) ];
	}

	/// <summary>The sessions the script draws and stages, as posted or as saved.</summary>
	public string EditorJson() => JsonSerializer.Serialize( new
	{
		schedules = Input.Schedules.Select( s => new
		{
			classes = Current is not null && s.Index is { } at && at < Current.Schedules.Count
				? MenuClasses( Current, Current.Schedules[ at ] )
				: [],
			sessions = s.Sessions.Select( x => new
			{
				name = x.Name ?? "",
				ranges = x.Ranges.Select( r => new { first = r.First, last = r.Last } ),
				skips = x.Skips.Select( r => new { first = r.First, last = r.Last } ),
				notHeld = x.NotHeld,
				notes = x.Notes ?? "",
				state = x.State ?? "",
				original = string.IsNullOrEmpty( x.Original ) ? (JsonElement?)null : JsonSerializer.Deserialize<JsonElement>( x.Original )
			} )
		} )
	}, JsonSerializerOptions.Web );

	private PageResult PageWithForm()
	{
		Panes = [ .. Input.Schedules.Select( ( s, i ) => new SchedulePane( $"{i}", s, Render( ProgramText.Join( Current?.Notes, Text( s.TakeNote ) ) ), i == 0, Current?.Notes ) ) ];
		return Page();
	}

	private static bool BadRange( DateRangeInput r ) => r.First is not { } first || r.Last is not { } last || first > last;

	private static bool BadSpan( DateRangeInput r ) => r.First is not { } first || r.Last is not { } last || first >= last;

	private static bool Overlap( List<DateRangeInput> ranges )
	{
		var sorted = ranges.OrderBy( r => r.First ).ToList();
		return sorted.Skip( 1 ).Where( ( r, i ) => r.First <= sorted[ i ].Last ).Any();
	}
}
