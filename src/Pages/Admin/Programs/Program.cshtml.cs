using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Admin.History;
using static Rtc.Web.Pages.Admin.Forms.FormValues;

namespace Rtc.Web.Pages.Admin.Programs;

/// <summary>A program's editor: one page whose Details and Schedules views show and hide; levels are staged on the page until Save.</summary>
public sealed partial class ProgramModel( RtcDbContext db, TimeProvider time ) : PageModel
{
	[EditsTable( nameof( SiteProgram ) )]
	public sealed class ProgramInput
	{
		public const string NameRule = "Enter 1 to 100 characters, not used by another program here.";
		public const string PublicPriceRule = "Enter an amount from $0 to $10,000, more than Price, or leave it blank.";
		public const string NotesRule = "Enter a list, one item per line starting with \"- \", with only the values and formatting shown, or leave it blank.";
		public const string LevelsRule = "Add at least one level; each needs a name of 100 characters or fewer, and its description only the values and formatting shown.";

		[Required, StringLength( 100 ), Rule( NameRule )]
		public string Name { get; set; } = "";

		[StringLength( 50 ), Rule( "Use 50 characters or fewer, or leave it blank." ), Display( Name = "Short Name" )]
		public string? ShortName { get; set; }

		[Range( 0, 10000 ), Rule( "Enter an amount from $0 to $10,000, or leave it blank." ), EditsColumn( nameof( SiteProgram.PriceCents ) )]
		public decimal? Price { get; set; }

		[Range( 0, 10000 ), Rule( PublicPriceRule ), Display( Name = "Public Price" ), EditsColumn( nameof( SiteProgram.PublicPriceCents ) )]
		public decimal? PublicPrice { get; set; }

		[StringLength( 50 ), Rule( "Use 50 characters or fewer, or leave it blank." ), Display( Name = "Per" ), EditsColumn( nameof( SiteProgram.PriceUnit ) )]
		public string? PriceUnit { get; set; }

		[Rule( "Pick a date, or leave it blank." ), Display( Name = "Registration Opens" )]
		public DateOnly? RegistrationDate { get; set; }

		[StringLength( 150 ), Rule( "Use 150 characters or fewer, or leave it blank." ), Display( Name = "Registration Note" ), EditsColumn( nameof( SiteProgram.RegistrationText ) )]
		public string? RegistrationText { get; set; }

		[Rule( "Pick Required, Not Required or Not Shown." )]
		public ProgramMembership? Membership { get; set; }

		[StringLength( 10000 ), Rule( StaffText.Rule ), Display( Name = "Description" ), EditsColumn( nameof( SiteProgram.Lede ) ), Markdown]
		public string? Lede { get; set; }

		[StringLength( 10000 ), Rule( NotesRule ), Display( Name = "Take Note List" ), Markdown]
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

	/// <param name="TimesIn">The schedules with weekly hours for this level, named in the delete confirm.</param>
	public sealed record LevelRow( int Index, LevelInput Level, ProgramLevel? Saved, IReadOnlyList<string> TimesIn );

	public sealed record PreviewRequest( string? Text );

	public const string ListHelp = "Optional markdown list (<code>- Item</code>) shown under Please Take Note on the program's page. See 'Formatting' for guidance.";

	[BindProperty( SupportsGet = true )]
	public int? Id { get; set; }

	/// <summary>When adding, from Add Program's menu; a saved program's group comes from the program.</summary>
	[BindProperty( SupportsGet = true )]
	public ProgramGroup Group { get; set; }

	[BindProperty]
	public ProgramInput Input { get; set; } = new();

	public string SiteCode { get; private set; } = "";

	public SiteProgram? Current { get; private set; }

	public IReadOnlyList<DataValues.Value> Values { get; private set; } = [];

	public StaffText.Result LedePreview { get; private set; } = new( "", [] );

	public StaffText.Result NotesPreview { get; private set; } = new( "", [] );

	public IReadOnlyList<LevelRow> LevelRows { get; private set; } = [];

	public ProgramGroup ProgramGroup => Current?.Group ?? Group;

	public string Heading => Id is null ? $"Add {ProgramGroup} Program" : "Edit Program";

	public string CrumbTitle => string.IsNullOrWhiteSpace( Input.Name ) ? Heading : Input.Name.Trim();

	public string PreviewUrl => Url.Page( "/Admin/Programs/Program", "Preview", new { site = SiteCode, id = Id } )!;

	public async Task<IActionResult> OnGetAsync()
	{
		if ( await LoadAsync() is not { } program ) return Id is null ? PageWithForm() : NotFound();

		Input = new ProgramInput
		{
			Name = program.Name,
			ShortName = program.ShortName,
			Price = Dollars( program.PriceCents ),
			PublicPrice = Dollars( program.PublicPriceCents ),
			PriceUnit = program.PriceUnit,
			RegistrationDate = program.RegistrationDate,
			RegistrationText = program.RegistrationText,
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

		var siteId = await db.Sites.Where( s => s.Code == SiteCode ).Select( s => s.Id ).SingleAsync();
		var name = Input.Name?.Trim() ?? "";
		var others = db.SitePrograms.Where( p => p.SiteId == siteId && !p.IsDeleted && p.Id != Id );

		if ( name.Length > 0 && await others.AnyAsync( p => p.Name == name ) )
		{
			AddError( nameof( Input.Name ), ProgramInput.NameRule );
		}

		if ( Input.PublicPrice is { } pub && ( Input.Price is not { } price || pub <= price ) )
		{
			AddError( nameof( Input.PublicPrice ), ProgramInput.PublicPriceRule );
		}

		var notes = Text( Input.Notes );
		if ( notes is not null && notes.Split( '\n' ).Where( l => l.Trim().Length > 0 ).Any( l => !ListLinePattern().IsMatch( l ) ) || Render( notes ).Blocks )
		{
			AddError( nameof( Input.Notes ), ProgramInput.NotesRule );
		}

		if ( Render( Text( Input.Lede ) ).Blocks )
		{
			AddError( nameof( Input.Lede ), StaffText.Rule );
		}

		var kept = Input.Levels.Where( l => l.State != "deleted" ).ToList();
		if ( kept.Count == 0 || kept.Any( l => string.IsNullOrWhiteSpace( l.Name ) || l.Name.Trim().Length > 100 || l.ShortName?.Trim().Length > 50 || Render( Text( l.Description ) ).Blocks ) )
		{
			AddError( nameof( Input.Levels ), ProgramInput.LevelsRule );
		}

		if ( !ModelState.IsValid ) return PageWithForm();

		var adding = program is null;

		if ( program is null )
		{
			var lastSort = await db.SitePrograms.Where( p => p.SiteId == siteId && p.Group == Group ).MaxAsync( p => (int?)p.Sort ) ?? 0;
			var slugs = await db.SitePrograms.Where( p => p.SiteId == siteId && !p.IsDeleted ).Select( p => p.Slug ).ToListAsync();
			program = new SiteProgram { SiteId = siteId, Group = Group, Slug = Unique( Slug( name ), slugs ), Name = "", Sort = lastSort + 1, Active = true, Schedules = [ new ProgramSchedule { Name = "Default Schedule" } ] };
			db.SitePrograms.Add( program );
		}

		var keys = new List<string>();
		var levels = new List<ProgramLevel>();
		foreach ( var level in kept )
		{
			var key = program.Levels.Any( l => l.Key == level.Key ) ? level.Key! : Unique( Slug( level.Name! ), [ .. keys, .. program.Levels.Select( l => l.Key ) ] );
			keys.Add( key );
			levels.Add( new ProgramLevel { Key = key, Name = level.Name!.Trim(), ShortName = Text( level.ShortName ), Description = Text( level.Description ) } );
		}

		program.Name = name;
		program.ShortName = Text( Input.ShortName );
		program.PriceCents = Cents( Input.Price );
		program.PublicPriceCents = Cents( Input.PublicPrice );
		program.PriceUnit = Text( Input.PriceUnit );
		program.RegistrationDate = Input.RegistrationDate;
		program.RegistrationText = Text( Input.RegistrationText );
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

	public async Task<IActionResult> OnPostPreviewAsync( [FromBody] PreviewRequest request )
	{
		Values = await DataValues.LoadAsync( db );
		var result = Render( request.Text );

		return new JsonResult( new { html = result.Html, problems = result.Problems.Select( p => new { message = p.Message, blocks = p.Blocks } ) } );
	}

	/// <returns>The schedules with weekly hours for <paramref name="levelKey"/>.</returns>
	public IReadOnlyList<string> SchedulesWithTimes( string? levelKey ) =>
		Current is null || levelKey is null ? [] : [ .. Current.Schedules.Where( s => s.Hours.Any( r => r.Cells.Any( c => c.LevelKey == levelKey && c.Times.Count > 0 ) ) ).Select( s => s.Name ) ];

	private PageResult PageWithForm()
	{
		LedePreview = Render( Text( Input.Lede ) );
		NotesPreview = Render( Text( Input.Notes ) );
		LevelRows = [ .. Input.Levels.Select( ( l, i ) => new LevelRow( i, l, Current?.Levels.FirstOrDefault( s => s.Key == l.Key ), SchedulesWithTimes( l.Key ) ) ) ];
		return Page();
	}

	private void AddError( string property, string message ) =>
		ModelState.AddModelError( $"{nameof( Input )}.{property}", message );

	private StaffText.Result Render( string? text ) =>
		StaffText.Render( text, DataValues.ByName( Values ), preview: true, Request.PathBase );

	private static string Slug( string name ) => SlugPattern().Replace( name.ToLowerInvariant(), "-" ).Trim( '-' ) is { Length: > 0 } slug ? slug : "program";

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

	[GeneratedRegex( @"^\s*- \S" )]
	private static partial Regex ListLinePattern();

	[GeneratedRegex( @"[^a-z0-9]+" )]
	private static partial Regex SlugPattern();
}
