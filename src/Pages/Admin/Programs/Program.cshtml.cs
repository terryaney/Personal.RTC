using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Admin.History;
using static Rtc.Web.Pages.Admin.Forms.FormValues;

namespace Rtc.Web.Pages.Admin.Programs;

/// <summary>A program's editor: one page whose Details, Schedules and child views show and hide; levels and a schedule's sessions are staged on the page until Save.</summary>
public sealed partial class ProgramModel( RtcDbContext db, TimeProvider time ) : PageModel
{
	[EditsTable( nameof( SiteProgram ) )]
	public sealed class ProgramInput
	{
		public const string NameRule = "Enter 1 to 100 characters, not used by another program here.";
		public const string SlugRule = "Use 1 to 80 lowercase letters, numbers and dashes (like junior-development), not used by another program here.";
		public const string PublicPriceRule = "Enter an amount from $0 to $10,000, more than Price, or leave it blank.";
		public const string LevelsRule = "Add at least one level; each needs a name of 100 characters or fewer, and its description only the values and formatting shown.";

		[Required, StringLength( 100 ), Rule( NameRule )]
		public string Name { get; set; } = "";

		/// <summary>Only when adding; a saved program's slug never changes.</summary>
		[Rule( SlugRule ), Display( Name = "URL" )]
		public string? Slug { get; set; }

		[StringLength( 50 ), Rule( "Use 50 characters or fewer, or leave it blank." ), Display( Name = "Short Name" )]
		public string? ShortName { get; set; }

		[Range( 0, 10000 ), Rule( "Enter an amount from $0 to $10,000, or leave it blank." ), EditsColumn( nameof( SiteProgram.PriceCents ) )]
		public decimal? Price { get; set; }

		[Range( 0, 10000 ), Rule( PublicPriceRule ), Display( Name = "Public Price" ), EditsColumn( nameof( SiteProgram.PublicPriceCents ) )]
		public decimal? PublicPrice { get; set; }

		[StringLength( 50 ), Rule( "Use 50 characters or fewer, or leave it blank." ), Display( Name = "Per" ), EditsColumn( nameof( SiteProgram.PriceUnit ) )]
		public string? PriceUnit { get; set; }

		[Rule( "Pick Required, Not Required or Not Shown." )]
		public ProgramMembership? Membership { get; set; }

		[StringLength( 10000 ), Rule( StaffText.Rule ), Display( Name = "Description" ), EditsColumn( nameof( SiteProgram.Lede ) ), Markdown]
		public string? Lede { get; set; }

		[StringLength( 10000 ), Rule( ProgramText.ListRule ), Display( Name = "Take Note List" ), Markdown]
		public string? Notes { get; set; }

		[Rule( LevelsRule ), Display( Name = "Level Descriptions" )]
		public List<LevelInput> Levels { get; set; } = [];
	}

	/// <param name="State">"new", "edited" or "deleted" while staged; empty for a saved level left as it was.</param>
	public sealed class LevelInput
	{
		public string? Key { get; set; }
		public string? Name { get; set; }
		public string? ShortName { get; set; }
		public string? Description { get; set; }
		public string? State { get; set; }
	}

	/// <summary>One schedule, posted by the schedule view's own form; no attributes that validate, since every post binds it.</summary>
	public sealed class ScheduleInput
	{
		public const string NameRule = "Enter 1 to 100 characters, not used by another of this program's schedules.";
		public const string SessionsRule = "Each session needs a name and dates, each first day on or before its last, no dates that overlap (within a session or across the schedule's sessions), and notes with only the values and formatting shown.";
		public const string HoursRule = "Each row needs at least one day, and each time must end after it starts.";

		/// <summary>The schedule's position in the program's list; null for a new schedule.</summary>
		public int? Index { get; set; }

		[Rule( NameRule )]
		public string? Name { get; set; }

		[Rule( ProgramText.ListRule ), Display( Name = "Take Note List" )]
		public string? TakeNote { get; set; }

		[Rule( SessionsRule )]
		public List<SessionInput> Sessions { get; set; } = [];

		[Rule( HoursRule ), Display( Name = "Weekly Hours" )]
		public List<HoursRowInput> Hours { get; set; } = [];
	}

	/// <param name="State">As <see cref="LevelInput.State"/>.</param>
	/// <param name="Original">The saved session as JSON, for Undo after a form is shown again; empty for a new one.</param>
	public sealed class SessionInput
	{
		public string? Name { get; set; }
		public List<DateRangeInput> Ranges { get; set; } = [];
		public List<DateRangeInput> Skips { get; set; } = [];
		public string? Notes { get; set; }
		public string? State { get; set; }
		public string? Original { get; set; }
	}

	public sealed class DateRangeInput
	{
		public DateOnly? First { get; set; }
		public DateOnly? Last { get; set; }
	}

	public sealed class HoursRowInput
	{
		public List<DayOfWeek> Days { get; set; } = [];
		public List<HoursCellInput> Cells { get; set; } = [];
	}

	public sealed class HoursCellInput
	{
		public string? LevelKey { get; set; }
		public List<TimeRangeInput> Times { get; set; } = [];
	}

	public sealed class TimeRangeInput
	{
		public TimeOnly? Start { get; set; }
		public TimeOnly? End { get; set; }
	}

	/// <param name="TimesIn">The schedules with weekly hours for this level, named in the delete confirm.</param>
	public sealed record LevelRow( int Index, LevelInput Level, ProgramLevel? Saved, IReadOnlyList<string> TimesIn );

	public sealed record PreviewRequest( string? Text );

	public const string ListHelp = "Optional markdown list (<code>- Item</code>) shown under Please Take Note on the program's page. See 'Formatting' for guidance.";

	public const string ScheduleListHelp = "Optional markdown list (<code>- Item</code>) appended to the program's notes for this schedule. See 'Formatting' for guidance.";

	[BindProperty( SupportsGet = true )]
	public int? Id { get; set; }

	/// <summary>When adding, from Add Program's menu; a saved program's group comes from the program.</summary>
	[BindProperty( SupportsGet = true )]
	public ProgramGroup Group { get; set; }

	// Named, so a post without this form's fields doesn't fall back to binding unprefixed names.
	[BindProperty( Name = nameof( Input ) )]
	public ProgramInput Input { get; set; } = new();

	[BindProperty( Name = nameof( Schedule ) )]
	public ScheduleInput Schedule { get; set; } = new();

	public string SiteCode { get; private set; } = "";

	public SiteProgram? Current { get; private set; }

	public IReadOnlyList<DataValues.Value> Values { get; private set; } = [];

	public StaffText.Result LedePreview { get; private set; } = new( "", [] );

	public StaffText.Result NotesPreview { get; private set; } = new( "", [] );

	public StaffText.Result TakeNotePreview { get; private set; } = new( "", [] );

	public IReadOnlyList<LevelRow> LevelRows { get; private set; } = [];

	/// <summary>True when the schedule form was posted and is shown again with its problems.</summary>
	public bool ScheduleShownAgain { get; private set; }

	public ProgramGroup ProgramGroup => Current?.Group ?? Group;

	public string Heading => Id is null ? $"Add {ProgramGroup} Program" : "Edit Program";

	public string CrumbTitle => string.IsNullOrWhiteSpace( Input.Name ) ? Heading : Input.Name.Trim();

	public string PreviewUrl => Url.Page( "/Admin/Programs/Program", "Preview", new { site = SiteCode, id = Id } )!;

	/// <summary>The public page's path before the slug, e.g. "/rtc/indoor/programs/".</summary>
	public string PublicPathPrefix => $"{Request.PathBase}/{SiteCode}/programs/";

	public async Task<IActionResult> OnGetAsync()
	{
		if ( await LoadAsync() is not { } program ) return Id is null ? PageWithForm() : NotFound();

		Input = new ProgramInput
		{
			Name = program.Name,
			Slug = program.Slug,
			ShortName = program.ShortName,
			Price = Dollars( program.PriceCents ),
			PublicPrice = Dollars( program.PublicPriceCents ),
			PriceUnit = program.PriceUnit,
			Membership = program.Membership,
			Lede = program.Lede,
			Notes = program.Notes,
			Levels = [ .. program.Levels.Select( l => new LevelInput { Key = l.Key, Name = l.Name, ShortName = l.ShortName, Description = l.Description, State = "" } ) ]
		};

		return PageWithForm();
	}

	public async Task<IActionResult> OnPostAsync()
	{
		var program = await LoadAsync();

		if ( Id is not null && program is null ) return NotFound();

		ClearState( nameof( Schedule ) );

		var siteId = await db.Sites.Where( s => s.Code == SiteCode ).Select( s => s.Id ).SingleAsync();
		var name = Input.Name?.Trim() ?? "";
		var others = db.SitePrograms.Where( p => p.SiteId == siteId && !p.IsDeleted && p.Id != Id );

		if ( name.Length > 0 && await others.AnyAsync( p => p.Name == name ) )
		{
			AddError( nameof( Input ), nameof( Input.Name ), ProgramInput.NameRule );
		}

		var slug = Input.Slug?.Trim() ?? "";
		if ( program is null && ( slug.Length is 0 or > 80 || !SlugPattern().IsMatch( slug ) || await others.AnyAsync( p => p.Slug == slug ) ) )
		{
			AddError( nameof( Input ), nameof( Input.Slug ), ProgramInput.SlugRule );
		}

		if ( Input.PublicPrice is { } pub && ( Input.Price is not { } price || pub <= price ) )
		{
			AddError( nameof( Input ), nameof( Input.PublicPrice ), ProgramInput.PublicPriceRule );
		}

		var notes = Text( Input.Notes );
		if ( !ProgramText.IsList( notes ) || Render( notes ).Blocks )
		{
			AddError( nameof( Input ), nameof( Input.Notes ), ProgramText.ListRule );
		}

		if ( Render( Text( Input.Lede ) ).Blocks )
		{
			AddError( nameof( Input ), nameof( Input.Lede ), StaffText.Rule );
		}

		var kept = Input.Levels.Where( l => l.State != "deleted" ).ToList();
		if ( kept.Count == 0 || kept.Any( l => string.IsNullOrWhiteSpace( l.Name ) || l.Name.Trim().Length > 100 || l.ShortName?.Trim().Length > 50 || Render( Text( l.Description ) ).Blocks ) )
		{
			AddError( nameof( Input ), nameof( Input.Levels ), ProgramInput.LevelsRule );
		}

		if ( !ModelState.IsValid ) return PageWithForm();

		var adding = program is null;

		if ( program is null )
		{
			var lastSort = await db.SitePrograms.Where( p => p.SiteId == siteId && p.Group == Group ).MaxAsync( p => (int?)p.Sort ) ?? 0;
			program = new SiteProgram { SiteId = siteId, Group = Group, Slug = slug, Name = "", Sort = lastSort + 1, Active = true, Schedules = [ new ProgramSchedule { Name = "Default Schedule" } ] };
			db.SitePrograms.Add( program );
		}

		var keys = new List<string>();
		var levels = new List<ProgramLevel>();
		foreach ( var level in kept )
		{
			var key = program.Levels.Any( l => l.Key == level.Key ) ? level.Key! : Unique( Slugify( level.Name! ), [ .. keys, .. program.Levels.Select( l => l.Key ) ] );
			keys.Add( key );
			levels.Add( new ProgramLevel { Key = key, Name = level.Name!.Trim(), ShortName = Text( level.ShortName ), Description = Text( level.Description ) } );
		}

		program.Name = name;
		program.ShortName = Text( Input.ShortName );
		program.PriceCents = Cents( Input.Price );
		program.PublicPriceCents = Cents( Input.PublicPrice );
		program.PriceUnit = Text( Input.PriceUnit );
		program.Membership = Input.Membership;
		program.Lede = Text( Input.Lede );
		program.Notes = notes;
		program.Levels = levels;

		// A deleted level's times go with it.
		var levelKeys = levels.Select( l => l.Key ).ToHashSet();
		program.Schedules = [ .. program.Schedules.Select( s => s with { Hours = [ .. s.Hours.Select( r => r with { Cells = [ .. r.Cells.Where( c => levelKeys.Contains( c.LevelKey ) ) ] } ) ] } ) ];

		var changedBy = User.FindFirstValue( ClaimTypes.Email )!;

		if ( adding )
		{
			await db.SaveChangesAsync();
			ContentHistoryWriter.AddCreated( db, program, IndexModel.Title, program.Name, changedBy, ClubTime.Now( time ) );
		}
		else if ( !ContentHistoryWriter.AddChanges( db, program, IndexModel.Title, program.Name, changedBy, ClubTime.Now( time ) ) )
		{
			TempData[ "Message" ] = ContentHistoryWriter.NothingChanged;
			return RedirectToPage( new { site = SiteCode, id = program.Id } );
		}

		await db.SaveChangesAsync();

		TempData[ "Message" ] = adding ? $"Added {program.Name}. Its Default Schedule is under Schedules." : $"Saved {program.Name}.";

		return RedirectToPage( new { site = SiteCode, id = program.Id } );
	}

	public async Task<IActionResult> OnPostScheduleAsync()
	{
		if ( await LoadAsync() is not { } program ) return NotFound();

		ClearState( nameof( Input ) );
		ResetInput( program );

		var index = Schedule.Index;
		if ( index is { } i && ( i < 0 || i >= program.Schedules.Count ) ) return NotFound();

		var name = Schedule.Name?.Trim() ?? "";
		if ( name.Length is 0 or > 100 || program.Schedules.Where( ( _, n ) => n != index ).Any( s => string.Equals( s.Name, name, StringComparison.OrdinalIgnoreCase ) ) )
		{
			AddError( nameof( Schedule ), nameof( Schedule.Name ), ScheduleInput.NameRule );
		}

		var takeNote = Text( Schedule.TakeNote );
		if ( !ProgramText.IsList( takeNote ) || Render( takeNote ).Blocks )
		{
			AddError( nameof( Schedule ), nameof( Schedule.TakeNote ), ProgramText.ListRule );
		}

		var sessions = Schedule.Sessions.Where( s => s.State != "deleted" ).ToList();
		static bool BadRange( DateRangeInput r ) => r.First is not { } first || r.Last is not { } last || first > last;
		static bool Overlap( List<DateRangeInput> ranges )
		{
			var sorted = ranges.OrderBy( r => r.First ).ToList();
			return sorted.Skip( 1 ).Where( ( r, i ) => r.First <= sorted[ i ].Last ).Any();
		}
		if ( sessions.Any( s => string.IsNullOrWhiteSpace( s.Name ) || s.Name.Trim().Length > 100 || s.Ranges.Count == 0 || s.Ranges.Any( BadRange ) || s.Skips.Any( BadRange )
			|| Overlap( s.Ranges ) || Overlap( s.Skips ) || Render( Text( s.Notes ) ).Blocks )
			|| Overlap( [ .. sessions.SelectMany( s => s.Ranges ) ] ) )
		{
			AddError( nameof( Schedule ), nameof( Schedule.Sessions ), ScheduleInput.SessionsRule );
		}

		if ( Schedule.Hours.Any( r => r.Days.Count == 0 || r.Cells.Any( c => c.Times.Any( t => t.Start is not { } start || t.End is not { } end || end <= start ) ) ) )
		{
			AddError( nameof( Schedule ), nameof( Schedule.Hours ), ScheduleInput.HoursRule );
		}

		if ( !ModelState.IsValid )
		{
			ScheduleShownAgain = true;
			return PageWithForm();
		}

		var levelKeys = program.Levels.Select( l => l.Key ).ToHashSet();
		var schedule = new ProgramSchedule
		{
			Name = name,
			TakeNote = takeNote,
			Sessions = [ .. sessions.Select( s => new ProgramSession
			{
				Name = s.Name!.Trim(),
				Ranges = [ .. s.Ranges.Select( r => new DateRange { First = r.First!.Value, Last = r.Last!.Value } ).OrderBy( r => r.First ) ],
				Skips = [ .. s.Skips.Select( r => new DateRange { First = r.First!.Value, Last = r.Last!.Value } ).OrderBy( r => r.First ) ],
				Notes = Text( s.Notes )
			} ) ],
			Hours = [ .. Schedule.Hours.Select( r => new HoursRow
			{
				Days = [ .. r.Days.Distinct().OrderBy( d => ( (int)d + 6 ) % 7 ) ],
				Cells = [ .. r.Cells
					.Where( c => c.LevelKey is not null && levelKeys.Contains( c.LevelKey ) && c.Times.Count > 0 )
					.Select( c => new HoursCell { LevelKey = c.LevelKey!, Times = [ .. c.Times.Select( t => new TimeRange { Start = t.Start!.Value, End = t.End!.Value } ).OrderBy( t => t.Start ) ] } ) ]
			} ) ]
		};

		program.Schedules = index is { } at
			? [ .. program.Schedules.Select( ( s, n ) => n == at ? schedule : s ) ]
			: [ .. program.Schedules, schedule ];

		if ( !ContentHistoryWriter.AddChanges( db, program, IndexModel.Title, program.Name, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ) ) )
		{
			TempData[ "Message" ] = ContentHistoryWriter.NothingChanged;
			return SchedulesRedirect( program );
		}

		await db.SaveChangesAsync();

		TempData[ "Message" ] = index is null ? $"Added the {name} schedule." : $"Saved the {name} schedule.";

		return SchedulesRedirect( program );
	}

	public async Task<IActionResult> OnPostDeleteScheduleAsync( int index )
	{
		if ( await LoadAsync() is not { } program ) return NotFound();
		if ( index < 0 || index >= program.Schedules.Count ) return NotFound();

		if ( program.Schedules.Count == 1 )
		{
			TempData[ "Error" ] = "A program needs at least one schedule.";
			return SchedulesRedirect( program );
		}

		var name = program.Schedules[ index ].Name;
		program.Schedules = [ .. program.Schedules.Where( ( _, n ) => n != index ) ];
		ContentHistoryWriter.AddChanges( db, program, IndexModel.Title, program.Name, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ) );
		await db.SaveChangesAsync();

		TempData[ "Message" ] = $"Deleted the {name} schedule. View History can restore it.";

		return SchedulesRedirect( program );
	}

	/// <param name="ids">The schedules' positions in their new order.</param>
	public async Task<IActionResult> OnPostSortSchedulesAsync( [FromBody] int[] ids )
	{
		if ( await LoadAsync() is not { } program ) return NotFound();

		if ( !ids.Order().SequenceEqual( Enumerable.Range( 0, program.Schedules.Count ) ) )
		{
			TempData[ "Error" ] = RowOrder.StaleMessage;
			return StatusCode( StatusCodes.Status409Conflict );
		}

		program.Schedules = [ .. ids.Select( i => program.Schedules[ i ] ) ];
		await db.SaveChangesAsync();

		return new NoContentResult();
	}

	public async Task<IActionResult> OnPostPreviewAsync( [FromBody] PreviewRequest request )
	{
		Values = await DataValues.LoadAsync( db );
		var result = Render( request.Text );

		return new JsonResult( new { html = result.Html, problems = result.Problems.Select( p => new { message = p.Message, blocks = p.Blocks } ) } );
	}

	/// <returns>The schedules with weekly hours for <paramref name="levelKey"/>.</returns>
	public IReadOnlyList<string> SchedulesWithTimes( string? levelKey ) =>
		Current is null || levelKey is null ? [] : [ .. Current.Schedules.Where( s => s.Hours.Any( r => r.Cells.Any( c => c.LevelKey == levelKey && c.Times.Count > 0 ) ) ).Select( s => s.Name ) ];

	/// <summary>The schedule editor's data: the saved levels and schedules, and the schedule shown again after a failed save.</summary>
	public string EditorJson()
	{
		object? open = null;
		if ( ScheduleShownAgain )
		{
			open = new
			{
				index = Schedule.Index,
				sessions = Schedule.Sessions.Select( s => new
				{
					name = s.Name ?? "",
					ranges = s.Ranges.Select( r => new { first = r.First, last = r.Last } ),
					skips = s.Skips.Select( r => new { first = r.First, last = r.Last } ),
					notes = s.Notes ?? "",
					state = s.State ?? "",
					original = string.IsNullOrEmpty( s.Original ) ? (JsonElement?)null : JsonSerializer.Deserialize<JsonElement>( s.Original )
				} ),
				hours = Schedule.Hours.Select( r => new
				{
					days = r.Days,
					cells = r.Cells.Select( c => new { levelKey = c.LevelKey, times = c.Times.Select( t => new { start = t.Start, end = t.End } ) } )
				} )
			};
		}

		return JsonSerializer.Serialize( new
		{
			levels = ( Current?.Levels ?? [] ).Select( l => new { key = l.Key, name = l.Name, label = l.ShortName ?? l.Name } ),
			notes = Current?.Notes ?? "",
			schedules = ( Current?.Schedules ?? [] ).Select( s => new
			{
				name = s.Name,
				takeNote = s.TakeNote ?? "",
				sessions = s.Sessions.Select( x => new { name = x.Name, ranges = x.Ranges, skips = x.Skips, notes = x.Notes ?? "" } ),
				hours = s.Hours
			} ),
			open
		}, JsonSerializerOptions.Web );
	}

	private RedirectToPageResult SchedulesRedirect( SiteProgram program ) =>
		RedirectToPage( null, null, new { site = SiteCode, id = program.Id }, "schedules" );

	private PageResult PageWithForm()
	{
		LedePreview = Render( Text( Input.Lede ) );
		NotesPreview = Render( Text( Input.Notes ) );
		TakeNotePreview = Render( ProgramText.Join( Current?.Notes, Text( Schedule.TakeNote ) ) );
		LevelRows = [ .. Input.Levels.Select( ( l, i ) => new LevelRow( i, l, Current?.Levels.FirstOrDefault( s => s.Key == l.Key ), SchedulesWithTimes( l.Key ) ) ) ];
		return Page();
	}

	/// <summary>The Details form's values as saved, for a page shown again from the schedule form.</summary>
	private void ResetInput( SiteProgram program ) => Input = new ProgramInput
	{
		Name = program.Name,
		Slug = program.Slug,
		ShortName = program.ShortName,
		Price = Dollars( program.PriceCents ),
		PublicPrice = Dollars( program.PublicPriceCents ),
		PriceUnit = program.PriceUnit,
		Membership = program.Membership,
		Lede = program.Lede,
		Notes = program.Notes,
		Levels = [ .. program.Levels.Select( l => new LevelInput { Key = l.Key, Name = l.Name, ShortName = l.ShortName, Description = l.Description, State = "" } ) ]
	};

	/// <summary>Both forms' inputs bind on every post; the other form's (unposted, so empty) mustn't count.</summary>
	private void ClearState( string prefix )
	{
		foreach ( var key in ModelState.Keys.Where( k => k.StartsWith( $"{prefix}.", StringComparison.Ordinal ) ).ToList() )
		{
			ModelState.Remove( key );
		}
	}

	private void AddError( string form, string property, string message ) =>
		ModelState.AddModelError( $"{form}.{property}", message );

	private StaffText.Result Render( string? text ) =>
		StaffText.Render( text, DataValues.ByName( Values ), preview: true, Request.PathBase );

	private static string Slugify( string name ) => SlugCharsPattern().Replace( ApostrophePattern().Replace( name.ToLowerInvariant(), "" ), "-" ).Trim( '-' ) is { Length: > 0 } slug ? slug : "level";

	/// <returns><paramref name="slug"/>, or with -2, -3… when <paramref name="taken"/> has it.</returns>
	private static string Unique( string slug, IReadOnlyCollection<string> taken )
	{
		var candidate = slug;
		for ( var n = 2; taken.Contains( candidate ); n++ )
		{
			candidate = $"{slug}-{n}";
		}
		return candidate;
	}

	/// <returns>The tracked program in the route; null when adding or not found.</returns>
	private async Task<SiteProgram?> LoadAsync()
	{
		SiteCode = AdminSite.FromRoute( HttpContext )!;
		Values = await DataValues.LoadAsync( db );
		Current = Id is null ? null : await db.SitePrograms.SingleOrDefaultAsync( p => p.Id == Id && p.Site.Code == SiteCode && !p.IsDeleted );
		return Current;
	}

	[GeneratedRegex( @"^[a-z0-9]+(-[a-z0-9]+)*$" )]
	private static partial Regex SlugPattern();

	[GeneratedRegex( @"[^a-z0-9]+" )]
	private static partial Regex SlugCharsPattern();

	[GeneratedRegex( "['’]" )]
	private static partial Regex ApostrophePattern();
}
