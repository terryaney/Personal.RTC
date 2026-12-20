using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Rtc.Web.Pages.Admin.Forms;

namespace Rtc.Web.Pages.Admin.Programs;

/// <summary>The program editor's last step: every schedule's Weekly Hours, one tab each, saved together.</summary>
public sealed class HoursModel( RtcDbContext db ) : ProgramStepModel( db )
{
	public sealed class HoursInput
	{
		public const string HoursRule = "Each row needs at least one day (a special day exactly one, and a name of up to 60 characters), each time must end after it starts, and the program needs at least one class time.";

		[Rule( HoursRule ), Display( Name = "Weekly Hours" )]
		public List<ScheduleHoursInput> Schedules { get; set; } = [];
	}

	public sealed class ScheduleHoursInput
	{
		/// <summary>The schedule's position; posted so a schedule with no rows still binds.</summary>
		public int Index { get; set; }

		public List<HoursRowInput> Rows { get; set; } = [];
	}

	public sealed class HoursRowInput
	{
		/// <summary>Posted for a special day, whose blank label would otherwise bind as a weekly row's null.</summary>
		public bool Special { get; set; }
		public string? Key { get; set; }
		public string? Label { get; set; }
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

	[BindProperty]
	public HoursInput Input { get; set; } = new();

	/// <summary>Save and Enable: the program shows on the public site once saved complete.</summary>
	[BindProperty]
	public bool Enable { get; set; }

	public override Step CurrentStep => Step.WeeklyHours;

	public async Task<IActionResult> OnGetAsync()
	{
		if ( await LoadAsync() is not { } program ) return NotFound();
		if ( program.Levels.Count == 0 ) return RedirectToPage( "/Admin/Programs/Levels", new { site = SiteCode, id = program.Id } );

		Input.Schedules = [ .. program.Schedules.Select( ( s, i ) => new ScheduleHoursInput
		{
			Index = i,
			Rows = [ .. HoursRow.InOrder( s.Hours ).Select( r => new HoursRowInput
			{
				Special = r.Label is not null,
				Key = r.Key,
				Label = r.Label,
				Days = r.Days,
				Cells = [ .. r.Cells.Select( c => new HoursCellInput { LevelKey = c.LevelKey, Times = [ .. c.Times.Select( t => new TimeRangeInput { Start = t.Start, End = t.End } ) ] } ) ]
			} ) ]
		} ) ];

		return Page();
	}

	public async Task<IActionResult> OnPostAsync()
	{
		if ( await LoadAsync() is not { } program ) return NotFound();

		if ( !Input.Schedules.Select( s => s.Index ).SequenceEqual( Enumerable.Range( 0, program.Schedules.Count ) ) )
		{
			TempData[ "Error" ] = StaleSchedules;
			return RedirectToPage();
		}

		var rows = Input.Schedules.SelectMany( s => s.Rows ).ToList();
		if ( rows.Any( r => r.Days.Count == 0 || ( r.Special && ( r.Days.Distinct().Count() != 1 || string.IsNullOrWhiteSpace( r.Label ) || r.Label.Trim().Length > 60 ) ) || r.Cells.Any( c => c.Times.Any( t => t.Start is not { } start || t.End is not { } end || end <= start ) ) )
			|| !rows.Any( r => r.Cells.Any( c => c.Times.Count > 0 ) ) )
		{
			AddError( nameof( Input.Schedules ), HoursInput.HoursRule );
		}

		if ( !ModelState.IsValid ) return Page();

		var wasComplete = ProgramChecks.IsComplete( program );
		Apply( program );

		if ( Enable )
		{
			program.Active = true;
		}

		await SaveAsync( program, Enable
			? $"Saved {program.Name}. It's enabled: it shows on the public site."
			: !wasComplete && !program.Active
				? $"{program.Name} is complete. It's still Disabled: Enabled in its row menu shows it on the public site."
				: $"Saved {program.Name}'s weekly hours." );

		return Continue( program );
	}

	/// <summary>The program's public page with the weekly hours as the form now reads, leaving out part-entered times; nothing is saved.</summary>
	public async Task<IActionResult> OnPostSitePreviewAsync( [FromServices] SiteValuesCache valuesCache, [FromServices] TimeProvider time )
	{
		if ( await LoadAsync() is not { } program ) return NotFound();

		if ( Input.Schedules.Select( s => s.Index ).SequenceEqual( Enumerable.Range( 0, program.Schedules.Count ) ) )
		{
			Apply( program );
		}

		return await SitePreviewAsync( program, valuesCache, time );
	}

	/// <remarks>Drops a row with no days and any time not ending after it starts, which only a preview posts.</remarks>
	private void Apply( SiteProgram program )
	{
		var levelKeys = program.Levels.Select( l => l.Key ).ToHashSet();
		var specialKeys = program.Schedules.SelectMany( s => s.Hours ).Select( r => r.Key ).OfType<string>().ToHashSet();
		program.Schedules = [ .. program.Schedules.Select( ( s, i ) => s with
		{
			Hours = [ .. HoursRow.InOrder( Input.Schedules[ i ].Rows.Where( r => r.Days.Count > 0 ).Select( r => new HoursRow
			{
				Key = !r.Special ? null : r.Key is not null && specialKeys.Remove( r.Key ) ? r.Key : program.NewSpecialKey(),
				Label = r.Special ? r.Label?.Trim() ?? "" : null,
				Days = [ .. r.Days.Distinct().OrderBy( d => ( (int)d + 6 ) % 7 ) ],
				Cells = [ .. r.Cells
					.Where( c => c.LevelKey is not null && levelKeys.Contains( c.LevelKey ) )
					.Select( c => new HoursCell
					{
						LevelKey = c.LevelKey!,
						Times = [ .. c.Times.Where( t => t.Start is { } start && t.End is { } end && end > start ).Select( t => new TimeRange { Start = t.Start!.Value, End = t.End!.Value } ).OrderBy( t => t.Start ) ]
					} )
					.Where( c => c.Times.Count > 0 ) ]
			} ) ) ]
		} ) ];
	}

	/// <summary>The levels (the grid's columns) and every schedule's rows, as posted or as saved.</summary>
	public string EditorJson() => JsonSerializer.Serialize( new
	{
		levels = Current!.Levels.Select( l => new { key = l.Key, name = l.Name, label = l.MediumName ?? l.Name } ),
		schedules = Input.Schedules.Select( s => new
		{
			rows = s.Rows.Select( r => new
			{
				key = r.Key,
				label = r.Special ? r.Label ?? "" : null,
				days = r.Days,
				cells = r.Cells.Select( c => new { levelKey = c.LevelKey, times = c.Times.Select( t => new { start = t.Start, end = t.End } ) } )
			} )
		} )
	}, JsonSerializerOptions.Web );
}
