using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Courts;

/// <summary>A Class / Program booking's names as they are now: a linked program's, schedule's and level's current names, or an event's title, falling back to the names saved on the booking (RTC-04).</summary>
public sealed class ProgramNames
{
	/// <summary>What a booking or series holds about its class: the links, and the names saved with them.</summary>
	public sealed record Link( int? ProgramId, string? ScheduleKey, string? LevelKey, int? EventId, string? Name, string? Schedule, string? Level, string? SpecialKey = null, string? Special = null );

	/// <param name="Name">Null when the booking has no program at all.</param>
	public sealed record Names( string? Name, string? Schedule, string? Level, string? CompactName = null, string? CompactLevel = null, string? Special = null )
	{
		public string? BookingTitle => BookingSave.ProgramTitle( CompactName ?? Name, CompactLevel ?? Level );

		/// <returns>"Instructional Leagues - Evening - USTA Level: 3.0+", with a special day's label last.</returns>
		public string? Full => BookingSave.ProgramFull( Name, Schedule, Level, Special );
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
			var level = link.LevelKey is null ? null : program.Levels.FirstOrDefault( l => l.Key == link.LevelKey );
			return new Names(
				program.Name,
				link.ScheduleKey is null ? null : program.Schedules.FirstOrDefault( s => s.Key == link.ScheduleKey )?.Name ?? link.Schedule,
				link.LevelKey is null ? null : level?.Name ?? link.Level,
				Compact( program.Name, program.MediumName, program.ShortName ),
				level is null ? null : Compact( level.Name, level.MediumName, level.ShortName ),
				link.SpecialKey is null ? null : program.Schedules.SelectMany( s => s.Hours ).FirstOrDefault( r => r.Key == link.SpecialKey )?.Label ?? link.Special
			);
		}

		if ( link.EventId is { } eventId && events.TryGetValue( eventId, out var title ) ) return new Names( title, null, null );

		return new Names( link.Name, link.Schedule, link.Level, Special: link.Special );
	}

	internal static string Compact( string name, string? mediumName, string? shortName ) =>
		!string.IsNullOrWhiteSpace( shortName ) ? shortName : !string.IsNullOrWhiteSpace( mediumName ) ? mediumName : name;

	public static Link Of( Booking booking ) => new( booking.SiteProgramId, booking.ProgramScheduleKey, booking.ProgramLevelKey, booking.EventId, booking.ProgramName, booking.ProgramSchedule, booking.ProgramLevel, booking.ProgramSpecialKey, booking.ProgramSpecial );
}
