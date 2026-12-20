using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Rtc.Web.Pages.Admin.Forms;
using static Rtc.Web.Pages.Admin.Forms.FormValues;

namespace Rtc.Web.Pages.Admin.Programs;

/// <summary>The program editor's Levels step: the levels grid, each row edited in place and kept in hidden inputs until Save and Continue.</summary>
public sealed class LevelsModel( RtcDbContext db ) : ProgramStepModel( db )
{
	public sealed class LevelsInput
	{
		public const string LevelsRule = "Add at least one level. Each needs a unique name of 100 characters or fewer. Use 50 characters or fewer for Medium Name and Short Name, and only the values and formatting shown for the description.";

		[Rule( LevelsRule ), Display( Name = "Levels" )]
		public List<LevelInput> Levels { get; set; } = [];
	}

	/// <param name="State">"new", "edited" or "deleted" while staged; empty for a saved level left as it was.</param>
	public sealed class LevelInput
	{
		public string? Key { get; set; }
		public string? DataValueKey { get; set; }
		public string? Name { get; set; }
		public string? MediumName { get; set; }
		public string? ShortName { get; set; }
		public string? Description { get; set; }
		public string? State { get; set; }
	}

	/// <param name="TimesIn">The schedules with weekly hours for this level, named in the delete confirm.</param>
	public sealed record LevelRow( int Index, LevelInput Level, ProgramLevel? Saved, IReadOnlyList<string> TimesIn, IReadOnlyList<DataValues.UseLocation>? KeyUsedIn = null );

	public const string KeyRule = $"{DataValues.KeyChars}, unique to this program, or leave it blank.";

	[BindProperty]
	public LevelsInput Input { get; set; } = new();

	public override Step CurrentStep => Step.Levels;

	public IReadOnlyList<LevelRow> LevelRows { get; private set; } = [];
	public DataKeyUsage? Usage { get; private set; }
	public string? ProgramValuePrefix => DataValues.ProgramPrefix( SiteCode, Current?.Key );
	private IReadOnlyList<DataValues.Use> uses = [];

	public async Task<IActionResult> OnGetAsync()
	{
		if ( await LoadAsync() is not { } program ) return NotFound();

		Input.Levels = [ .. program.Levels.Select( l => new LevelInput { Key = l.Key, DataValueKey = l.DataValueKey, Name = l.Name, MediumName = l.MediumName, ShortName = l.ShortName, Description = l.Description, State = "" } ) ];
		await LoadUsageAsync( program );

		return PageWithForm();
	}

	public async Task<IActionResult> OnPostAsync()
	{
		if ( await LoadAsync() is not { } program ) return NotFound();
		await LoadUsageAsync( program );

		var kept = Input.Levels.Where( l => l.State != "deleted" ).ToList();
		var names = kept.Select( l => l.Name?.Trim().ToLowerInvariant() ).ToList();
		var savedLevels = program.Levels.ToDictionary( l => l.Key );
		var retainedKeys = kept.Select( l => l.Key ).OfType<string>().Where( savedLevels.ContainsKey ).ToList();
		if ( kept.Count == 0 || names.Distinct().Count() < names.Count
			|| retainedKeys.Distinct().Count() < retainedKeys.Count
			|| kept.Any( l => string.IsNullOrWhiteSpace( l.Name ) || l.Name.Trim().Length > 100 || l.MediumName?.Trim().Length > 50 || l.ShortName?.Trim().Length > 50
				|| Render( Text( l.Description ) ).Blocks ) )
		{
			AddError( nameof( Input.Levels ), LevelsInput.LevelsRule );
		}
		var keys = kept.Select( l => Text( l.DataValueKey ) ).OfType<string>().ToList();
		if ( keys.Distinct( StringComparer.OrdinalIgnoreCase ).Count() < keys.Count || keys.Any( k => k.Length > 50 || !Regex.IsMatch( k, DataValues.KeyPattern ) ) )
		{
			AddError( nameof( Input.Levels ), $"Data Value Key: {KeyRule}" );
		}

		var postedTokens = kept.SelectMany( l => StaffText.TokenNames( l.Description ) ).ToList();
		foreach ( var level in kept )
		{
			if ( level.Key is not { } levelKey || !savedLevels.TryGetValue( levelKey, out var saved ) || saved.DataValueKey == Text( level.DataValueKey ) ) continue;
			if ( DataValues.LevelPrefix( ProgramValuePrefix, saved.DataValueKey ) is not { } prefix ) continue;
			var used = DataValues.UsedUnder( uses, prefix );
			if ( used.Count > 0 || postedTokens.Any( t => t.StartsWith( prefix, StringComparison.OrdinalIgnoreCase ) ) )
			{
				AddError( nameof( Input.Levels ), $"The Data Value Key for {saved.Name} can't change while it is used." );
			}
		}

		if ( !ModelState.IsValid ) return PageWithForm();

		Apply( program, kept );

		await SaveAsync( program, $"Saved {program.Name}'s levels." );

		return Continue( program );
	}

	/// <summary>The program's public page with the levels as the form now reads, leaving out a level with no name yet; nothing is saved.</summary>
	public async Task<IActionResult> OnPostSitePreviewAsync( [FromServices] SiteValuesCache valuesCache, [FromServices] TimeProvider time )
	{
		if ( await LoadAsync() is not { } program ) return NotFound();

		Apply( program, Input.Levels.Where( l => l.State != "deleted" && !string.IsNullOrWhiteSpace( l.Name ) ) );

		return await SitePreviewAsync( program, valuesCache, time );
	}

	private static void Apply( SiteProgram program, IEnumerable<LevelInput> kept )
	{
		var savedKeys = program.Levels.Select( l => l.Key ).ToHashSet();
		var levels = new List<ProgramLevel>();
		foreach ( var level in kept )
		{
			var key = level.Key is { } savedKey && savedKeys.Remove( savedKey ) ? savedKey : program.NewLevelKey();
			levels.Add( new ProgramLevel { Key = key, DataValueKey = Text( level.DataValueKey ), Name = level.Name!.Trim(), MediumName = Text( level.MediumName ), ShortName = Text( level.ShortName ), Description = Text( level.Description ) } );
		}

		program.Levels = levels;

		// A deleted level's times go with it.
		var levelKeys = levels.Select( l => l.Key ).ToHashSet();
		program.Schedules = [ .. program.Schedules.Select( s => s with { Hours = [ .. s.Hours.Select( r => r with { Cells = [ .. r.Cells.Where( c => levelKeys.Contains( c.LevelKey ) ) ] } ) ] } ) ];
	}

	private PageResult PageWithForm()
	{
		LevelRows = [ .. Input.Levels.Select( ( l, i ) =>
		{
			var saved = Current?.Levels.FirstOrDefault( s => s.Key == l.Key );
			return new LevelRow( i, l, saved, SchedulesWithTimes( l.Key ), DataValues.UsedUnder( uses, DataValues.LevelPrefix( ProgramValuePrefix, saved?.DataValueKey ) ) );
		} ) ];
		return Page();
	}

	private async Task LoadUsageAsync( SiteProgram program )
	{
		if ( ProgramValuePrefix is not { } prefix || !program.Levels.Any( l => l.DataValueKey is not null ) ) return;

		uses = await DataValues.LoadUsesAsync( Db );
		Usage = await DataKeyUsage.LoadAsync( Db, uses, $"{program.Name} Levels", [ $"{prefix}level." ], Request.PathBase );
	}

	/// <returns>The schedules with weekly hours for <paramref name="levelKey"/>.</returns>
	private IReadOnlyList<string> SchedulesWithTimes( string? levelKey ) =>
		Current is null || levelKey is null ? [] : [ .. Current.Schedules.Where( s => s.Hours.Any( r => r.Cells.Any( c => c.LevelKey == levelKey && c.Times.Count > 0 ) ) ).Select( s => s.Name ) ];

}
