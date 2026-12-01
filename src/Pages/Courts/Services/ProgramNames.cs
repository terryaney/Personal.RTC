using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Courts;

/// <summary>A Class / Program booking's names as they are now: a linked program's, schedule's and level's current names, or an event's title, falling back to the names saved on the booking (RTC-04).</summary>
public sealed class ProgramNames
{
	/// <summary>What a booking or series holds about its class: the links, and the names saved with them.</summary>
	public sealed record Link( int? ProgramId, string? ScheduleKey, string? LevelKey, int? EventId, string? Name, string? Schedule, string? Level );

	/// <param name="Name">Null when the booking has no program at all.</param>
	public sealed record Names( string? Name, string? Schedule, string? Level )
	{
		/// <returns>"Junior Development – Red Ball", as the schedule shows it.</returns>
		public string? Title => BookingSave.ProgramTitle( Name, Level );

		/// <returns>"Instructional Leagues – Evening – USTA Level: 3.0+", as the picker lists it.</returns>
		public string? Full => BookingSave.ProgramFull( Name, Schedule, Level );
	}

	private readonly Dictionary<int, SiteProgram> programs;
	private readonly Dictionary<int, string> events;

	private ProgramNames( Dictionary<int, SiteProgram> programs, Dictionary<int, string> events )
	{
		this.programs = programs;
		this.events = events;
	}

	/// <summary>The site's programs and every event, deleted ones included, since a booking may still point at one.</summary>
	public static async Task<ProgramNames> LoadAsync( RtcDbContext db, int siteId ) => new(
		await db.SitePrograms.AsNoTracking().Where( p => p.SiteId == siteId ).ToDictionaryAsync( p => p.Id ),
		await db.Events.AsNoTracking().ToDictionaryAsync( e => e.Id, e => e.Title )
	);

	public Names For( Link link )
	{
		if ( link.ProgramId is { } id && programs.TryGetValue( id, out var program ) )
		{
			return new Names(
				program.Name,
				link.ScheduleKey is null ? null : program.Schedules.FirstOrDefault( s => s.Key == link.ScheduleKey )?.Name ?? link.Schedule,
				link.LevelKey is null ? null : program.Levels.FirstOrDefault( l => l.Key == link.LevelKey )?.Name ?? link.Level
			);
		}

		if ( link.EventId is { } eventId && events.TryGetValue( eventId, out var title ) ) return new Names( title, null, null );

		return new Names( link.Name, link.Schedule, link.Level );
	}

	public static Link Of( Booking booking ) => new( booking.SiteProgramId, booking.ProgramScheduleKey, booking.ProgramLevelKey, booking.EventId, booking.ProgramName, booking.ProgramSchedule, booking.ProgramLevel );
}
