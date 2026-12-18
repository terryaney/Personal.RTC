using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.Programs;

/// <summary>What <c>Shared/Public/_ProgramPage</c> shows: a program's page, on the site and in the admin's live preview.</summary>
/// <param name="LedeHtml">The program's Description, rendered; empty with none.</param>
/// <param name="Schedules">At least one; the page switches between them in place when there are several.</param>
public sealed record ProgramPage( PublicLayout.SiteInfo Site, int Id, string Name, string LedeHtml, KeyFacts.View Facts, IReadOnlyList<ProgramModel.Schedule> Schedules )
{
	/// <param name="program">Its unsaved changes too, for the preview; it's shown with <paramref name="programs"/> even when not among them.</param>
	/// <param name="programs">The site's programs the public site shows, in order.</param>
	public static async Task<ProgramPage> LoadAsync( RtcDbContext db, SiteValuesCache.Snapshot snapshot, string pathBase, DateOnly today, Site site, SiteProgram program, IReadOnlyList<SiteProgram> programs )
	{
		var season = await db.SiteSeasons.AsNoTracking()
			.Where( s => s.SiteId == site.Id && s.LastDate >= today )
			.OrderBy( s => s.FirstDate )
			.FirstOrDefaultAsync();

		var day = ( await SiteHours.LoadAsync( db, today, today ) ).For( site.Id, today );
		var values = snapshot.Texts( site.Code );
		List<SiteProgram> shown = programs.Any( p => p.Id == program.Id ) ? [ .. programs.Select( p => p.Id == program.Id ? program : p ) ] : [ .. programs, program ];

		return new ProgramPage(
			PublicLayout.Info( site ),
			program.Id,
			program.Name,
			string.IsNullOrWhiteSpace( program.Lede ) ? "" : StaffText.Render( program.Lede, values, false, pathBase ).Html,
			KeyFacts.For( site, program, shown, today ),
			[ .. program.Schedules.Select( ( schedule, i ) =>
				ProgramModel.ScheduleFor( $"schedule-{i + 1}", site, program, schedule, season, ClassTimes.RunsOn( schedule, day ), values, pathBase, today ) ) ]
		);
	}

	/// <returns>The site's programs the public site shows, in order.</returns>
	public static async Task<IReadOnlyList<SiteProgram>> ShownAsync( RtcDbContext db, int siteId ) =>
		await db.SitePrograms.AsNoTracking()
			.Where( p => p.SiteId == siteId && p.Active && !p.IsDeleted )
			.OrderBy( p => p.Sort )
			.ToListAsync();
}
