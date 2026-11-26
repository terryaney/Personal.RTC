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

	public PublicLayout.SiteInfo Site { get; private set; } = null!;

	public int Id { get; private set; }

	public string Name { get; private set; } = "";

	/// <summary>The program's Description, rendered; empty with none.</summary>
	public string LedeHtml { get; private set; } = "";

	public KeyFacts.View Facts { get; private set; } = null!;

	/// <summary>At least one; the page switches between them in place when there are several.</summary>
	public IReadOnlyList<Schedule> Schedules { get; private set; } = [];

	public async Task<IActionResult> OnGetAsync( string site, string slug )
	{
		var today = ClubTime.Today( time );
		var code = site.ToLowerInvariant();

		var row = await db.Sites.AsNoTracking().SingleOrDefaultAsync( s => s.Code == code );
		if ( row is null ) return NotFound();

		var programs = await db.SitePrograms.AsNoTracking()
			.Where( p => p.SiteId == row.Id && p.Active && !p.IsDeleted )
			.OrderBy( p => p.Sort )
			.ToListAsync();

		var program = programs.SingleOrDefault( p => string.Equals( p.Slug, slug, StringComparison.OrdinalIgnoreCase ) );
		if ( program is null ) return NotFound();

		var season = await db.SiteSeasons.AsNoTracking()
			.Where( s => s.SiteId == row.Id && s.LastDate >= today )
			.OrderBy( s => s.FirstDate )
			.FirstOrDefaultAsync();

		var day = ( await SiteHours.LoadAsync( db, today, today ) ).For( row.Id, today );
		var values = valuesCache.Get( db ).Texts( row.Code );
		string pathBase = Request.PathBase;

		Site = PublicLayout.Info( row );
		Id = program.Id;
		Name = program.Name;
		LedeHtml = string.IsNullOrWhiteSpace( program.Lede ) ? "" : StaffText.Render( program.Lede, values, false, pathBase ).Html;
		Facts = KeyFacts.For( row, program, programs, today );

		Schedules = [ .. program.Schedules.Select( ( schedule, i ) =>
		{
			var notes = string.Join( "\n", new[] { program.Notes, schedule.TakeNote }.Where( n => !string.IsNullOrWhiteSpace( n ) ).Select( n => n!.Trim() ) );

			return new Schedule(
				$"schedule-{i + 1}",
				schedule.Name,
				Sessions.For( row, schedule, season, values, pathBase, today ),
				ClassTimes.For( program, schedule, ClassTimes.RunsOn( schedule, day ), today.DayOfWeek, values, pathBase ),
				notes == "" ? "" : StaffText.Render( notes, values, false, pathBase ).Html
			);
		} ) ];

		return Page();
	}
}
