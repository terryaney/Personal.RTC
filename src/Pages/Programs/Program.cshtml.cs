using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.Programs;

public sealed class ProgramModel( RtcDbContext db, TimeProvider time, SiteValuesCache valuesCache ) : PageModel
{
	/// <param name="Id">The schedule's tab pane id.</param>
	/// <param name="NotesHtml">Please Take Note: the program's notes, then this schedule's, rendered; empty with neither.</param>
	public sealed record Schedule( string Id, string Name, Sessions.View Sessions, ClassTimes.View ClassTimes, string NotesHtml );

	/// <summary>What <c>Shared/Public/_SchedulePanes</c> shows; several schedules switch in place from <c>_ScheduleTiles</c>.</summary>
	public sealed record ScheduleList( string ProgramName, IReadOnlyList<Schedule> Schedules );

	public ProgramPage ProgramPage { get; private set; } = null!;

	public async Task<IActionResult> OnGetAsync( string site, string slug )
	{
		var code = site.ToLowerInvariant();

		var row = await db.Sites.AsNoTracking().SingleOrDefaultAsync( s => s.Code == code );
		if ( row is null ) return NotFound();

		var programs = await ProgramPage.ShownAsync( db, row.Id );
		var program = programs.SingleOrDefault( p => string.Equals( p.Slug, slug, StringComparison.OrdinalIgnoreCase ) );
		if ( program is null ) return NotFound();

		ProgramPage = await ProgramPage.LoadAsync( db, valuesCache.Get( db ), Request.PathBase, ClubTime.Today( time ), row, program, programs );

		return Page();
	}

	/// <param name="runsToday"><see cref="ClassTimes.RunsOn"/> for today.</param>
	public static Schedule ScheduleFor( string id, Site site, SiteProgram program, ProgramSchedule schedule, SiteSeason? season, bool runsToday, IReadOnlyDictionary<string, string?> values, string pathBase, DateOnly today )
	{
		var notes = string.Join( "\n", new[] { program.Notes, schedule.TakeNote }.Where( n => !string.IsNullOrWhiteSpace( n ) ).Select( n => n!.Trim() ) );

		return new Schedule(
			id,
			schedule.Name,
			Sessions.For( site, program, schedule, season, values, pathBase, today ),
			ClassTimes.For( program, schedule, Sessions.Current( schedule, today ), runsToday, today.DayOfWeek, values, pathBase ),
			notes == "" ? "" : StaffText.Render( notes, values, false, pathBase ).Html
		);
	}
}
