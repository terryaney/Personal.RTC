using Microsoft.EntityFrameworkCore;
using Rtc.Import.Report;
using Rtc.Web.Pages.Admin.Programs;

namespace Rtc.Import.Tables;

/// <summary>
/// With <c>Import:Data</c> set to Programs, runs Schedule Session for every Indoor program's levels, special days and sessions in the current season,
/// each class on one court: the lowest-numbered one free on its first date. Dates that court can't take are skipped, as Schedule Session does once confirmed.
/// </summary>
internal static class ProgramScheduleImport
{
	private const string CreatedBy = "import";
	private const string Account = "Import";

	public static async Task ImportAsync( RtcDbContext db, ImportReport report, CancellationToken cancellationToken )
	{
		var now = ClubTime.Now( TimeProvider.System );
		var today = DateOnly.FromDateTime( now );
		var site = await db.Sites.SingleAsync( s => s.Code == "indoor", cancellationToken );
		var season = await AutoSchedule.DefaultRangeAsync( db, site.Id, today );
		var courts = await db.Courts.Where( c => c.SiteId == site.Id && c.Active ).Select( c => c.Number ).OrderBy( n => n ).ToListAsync( cancellationToken );
		var programs = await db.SitePrograms.Include( p => p.Site ).Where( p => p.SiteId == site.Id && !p.IsDeleted )
			.OrderBy( p => p.Group ).ThenBy( p => p.Sort ).ToListAsync( cancellationToken );

		var table = report.Table( "Program schedule (Indoor)", sourceRows: null, "Program", "Schedule", "Class", "Session", "Courts", "Booked", "Skipped" );
		foreach ( var program in programs )
		{
			foreach ( var week in AutoSchedule.Weeks( program ) )
			{
				foreach ( var choice in AutoSchedule.Choices( program, week.Schedule ).Where( c => week.Blocks.Any( c.Is ) || week.Ungrouped.Any( c.Is ) ) )
				{
					var name = choice.Special?.Label is { } label ? $"{choice.Level.Name}, {label}" : choice.Level.Name;
					var sessions = week.Schedule.Sessions.Count == 0
						? [ ( Index: (int?)null, Session: AutoSchedule.Sessions( week.Schedule, AutoSchedule.FirstClassDate( week, choice, season, now ), season.Last )[ 0 ] ) ]
						: AutoSchedule.UpcomingSessions( week.Schedule, today )
							.Where( s => s.Session.Ranges.Any( r => r.First <= season.Last && r.Last >= season.First ) )
							.Select( s => ( Index: (int?)s.Index, s.Session ) ).ToList();

					foreach ( var (index, session) in sessions )
					{
						var plan = AutoSchedule.BuildPlan( week, choice, [ session ], now );
						if ( plan.Error is { } planError )
						{
							table.Row( program.Name, week.Schedule.Name, name, session.Name, "", 0, planError );
							continue;
						}

						var problems = await AutoSchedule.CourtProblemsAsync( db, program.Site, plan, courts );
						var picked = AutoSchedule.Days( plan ).ToDictionary( d => d, d => courts.FirstOrDefault( c => !problems[ d ].ContainsKey( c ) ) );
						if ( picked.Where( p => p.Value == 0 ).Select( p => (DayOfWeek?)p.Key ).FirstOrDefault() is { } full )
						{
							table.Row( program.Name, week.Schedule.Name, name, session.Name, "", 0, $"No court free for the first {full} class" );
							continue;
						}

						var range = session.Ranges[ 0 ];
						var result = await AutoSchedule.RunAsync( db, program, week.Schedule, choice, index,
							picked.ToDictionary( p => p.Key, p => new[] { p.Value } ), index is null ? range.First : null, index is null ? range.Last : null,
							confirmed: true, CreatedBy, Account, now );
						var courtsByDay = string.Join( ", ", picked.OrderBy( p => AutoSchedule.Weekday( p.Key ) ).Select( p => $"{p.Key.ToString()[ ..3 ]} {p.Value}" ) );
						table.Row( program.Name, week.Schedule.Name, name, session.Name, courtsByDay, result.Booked, result.Error ?? ( result.Conflicts.Count == 0 ? "" : $"{result.Conflicts.Count} dates" ) );
					}
				}
			}
		}
	}
}
