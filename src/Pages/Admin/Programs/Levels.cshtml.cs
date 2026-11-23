using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Admin.History;
using static Rtc.Web.Pages.Admin.Forms.FormValues;

namespace Rtc.Web.Pages.Admin.Programs;

/// <summary>The program editor's Levels step: the levels grid, each row edited in place and kept in hidden inputs until Save and Continue.</summary>
public sealed partial class LevelsModel( RtcDbContext db, TimeProvider time ) : ProgramStepModel( db, time )
{
	[EditsTable( nameof( SiteProgram ) )]
	public sealed class LevelsInput
	{
		public const string LevelsRule = "Add at least one level; each needs a name of 100 characters or fewer that no other level has, and its description only the values and formatting shown.";

		[Rule( LevelsRule ), Display( Name = "Levels" )]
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

	[BindProperty]
	public LevelsInput Input { get; set; } = new();

	public override Step CurrentStep => Step.Levels;

	public IReadOnlyList<LevelRow> LevelRows { get; private set; } = [];

	public async Task<IActionResult> OnGetAsync()
	{
		if ( await LoadAsync() is not { } program ) return NotFound();

		Input.Levels = [ .. program.Levels.Select( l => new LevelInput { Key = l.Key, Name = l.Name, ShortName = l.ShortName, Description = l.Description, State = "" } ) ];

		return PageWithForm();
	}

	public async Task<IActionResult> OnPostAsync()
	{
		if ( await LoadAsync() is not { } program ) return NotFound();

		var kept = Input.Levels.Where( l => l.State != "deleted" ).ToList();
		var names = kept.Select( l => l.Name?.Trim().ToLowerInvariant() ).ToList();
		if ( kept.Count == 0 || names.Distinct().Count() < names.Count
			|| kept.Any( l => string.IsNullOrWhiteSpace( l.Name ) || l.Name.Trim().Length > 100 || l.ShortName?.Trim().Length > 50 || Render( Text( l.Description ) ).Blocks ) )
		{
			AddError( nameof( Input.Levels ), LevelsInput.LevelsRule );
		}

		if ( !ModelState.IsValid ) return PageWithForm();

		var keys = new List<string>();
		var levels = new List<ProgramLevel>();
		foreach ( var level in kept )
		{
			var key = program.Levels.Any( l => l.Key == level.Key ) ? level.Key! : Unique( Slugify( level.Name! ), [ .. keys, .. program.Levels.Select( l => l.Key ) ] );
			keys.Add( key );
			levels.Add( new ProgramLevel { Key = key, Name = level.Name!.Trim(), ShortName = Text( level.ShortName ), Description = Text( level.Description ) } );
		}

		program.Levels = levels;

		// A deleted level's times go with it.
		var levelKeys = levels.Select( l => l.Key ).ToHashSet();
		program.Schedules = [ .. program.Schedules.Select( s => s with { Hours = [ .. s.Hours.Select( r => r with { Cells = [ .. r.Cells.Where( c => levelKeys.Contains( c.LevelKey ) ) ] } ) ] } ) ];

		await SaveAsync( program, $"Saved {program.Name}'s levels." );

		return Continue( program );
	}

	private PageResult PageWithForm()
	{
		LevelRows = [ .. Input.Levels.Select( ( l, i ) => new LevelRow( i, l, Current?.Levels.FirstOrDefault( s => s.Key == l.Key ), SchedulesWithTimes( l.Key ) ) ) ];
		return Page();
	}

	/// <returns>The schedules with weekly hours for <paramref name="levelKey"/>.</returns>
	private IReadOnlyList<string> SchedulesWithTimes( string? levelKey ) =>
		Current is null || levelKey is null ? [] : [ .. Current.Schedules.Where( s => s.Hours.Any( r => r.Cells.Any( c => c.LevelKey == levelKey && c.Times.Count > 0 ) ) ).Select( s => s.Name ) ];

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

	[GeneratedRegex( @"[^a-z0-9]+" )]
	private static partial Regex SlugCharsPattern();

	[GeneratedRegex( "['’]" )]
	private static partial Regex ApostrophePattern();
}
