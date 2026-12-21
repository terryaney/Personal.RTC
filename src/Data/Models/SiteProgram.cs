namespace Rtc.Web.Data;

public enum ProgramGroup { Junior, Adult, Senior }

public enum ProgramMembership { Required, NotRequired }

public class SiteProgram
{
	public int Id { get; set; }
	public int SiteId { get; set; }
	public Site Site { get; set; } = null!;
	/// <summary>Set when the program is added; staff can't change it.</summary>
	public ProgramGroup Group { get; set; }
	/// <summary>The public page's URL segment; unique within the site's programs that aren't deleted.</summary>
	public required string Slug { get; set; }
	public required string Name { get; set; }
	public string? Key { get; set; }
	public string? MediumName { get; set; }
	public string? ShortName { get; set; }
	public string? Lede { get; set; }
	/// <summary>The members' price, or everyone's when <see cref="PublicPriceCents"/> is null.</summary>
	public int? PriceCents { get; set; }
	public int? PublicPriceCents { get; set; }
	public string? PriceUnit { get; set; }
	public ProgramMembership Membership { get; set; } = ProgramMembership.NotRequired;
	public bool RecordDropInNames { get; set; }
	/// <summary>The most drop-in attendees one class takes, which members' online reservations obey; null has no limit, and always null without <see cref="RecordDropInNames"/>.</summary>
	public int? MaxDropIns { get; set; }
	/// <summary>Left out of the public menus and lists; its page still opens by its URL and bookings can still pick it.</summary>
	public bool Hidden { get; set; }
	/// <summary>A markdown list shown under Please Take Note; each schedule's TakeNote is added after it.</summary>
	public string? Notes { get; set; }
	/// <summary>At least one; each level is a column of every schedule's weekly hours, in this order.</summary>
	public List<ProgramLevel> Levels { get; set; } = [];
	/// <summary>At least one; the public page switches between them when there are several.</summary>
	public List<ProgramSchedule> Schedules { get; set; } = [];
	/// <summary>The number the next new level, schedule or special day key takes ("L4", "S5", "D6"); it never goes down, so a deleted one's key is never handed out again.</summary>
	public int NextKey { get; set; } = 1;
	/// <summary>Order within the site's programs of the same group.</summary>
	public int Sort { get; set; }
	/// <summary>Shown on the public site; staff call it Enabled.</summary>
	public bool Active { get; set; }
	public bool IsDeleted { get; set; }

	/// <returns>A new level's key, "L4", taking the next number.</returns>
	public string NewLevelKey() => $"L{NextKey++}";

	/// <returns>A new schedule's key, "S5", taking the next number.</returns>
	public string NewScheduleKey() => $"S{NextKey++}";

	/// <returns>A new special day's key, "D6", taking the next number.</returns>
	public string NewSpecialKey() => $"D{NextKey++}";

	/// <summary>Keys every level "L1", "L2"…, then every schedule, then every special day, in order, from 1, with the weekly hours following; for a program built from imported or sample data, before it's saved.</summary>
	public void Rekey()
	{
		NextKey = 1;
		var levels = Levels.ToDictionary( l => l.Key, _ => NewLevelKey() );

		Levels = [ .. Levels.Select( l => l with { Key = levels[ l.Key ] } ) ];
		Schedules = [ .. Schedules.Select( s => s with
		{
			Key = NewScheduleKey(),
			Hours = [ .. s.Hours.Select( r => r with { Cells = [ .. r.Cells.Where( c => levels.ContainsKey( c.LevelKey ) ).Select( c => c with { LevelKey = levels[ c.LevelKey ] } ) ] } ) ]
		} ) ];
		Schedules = [ .. Schedules.Select( s =>
		{
			var hours = s.Hours.Select( r => ( Old: r.Key, Row: r with { Key = r.Label is null ? null : NewSpecialKey() } ) ).ToList();
			var specials = hours.Where( h => h.Old is not null && h.Row.Key is not null ).DistinctBy( h => h.Old ).ToDictionary( h => h.Old!, h => h.Row.Key! );
			return s with
			{
				Hours = [ .. hours.Select( h => h.Row ) ],
				Sessions = [ .. s.Sessions.Select( x => x with
				{
					NotHeld = [ .. x.NotHeld
						.Where( n => levels.ContainsKey( n.LevelKey ) && ( n.SpecialKey is null || specials.ContainsKey( n.SpecialKey ) ) )
						.Select( n => n with { LevelKey = levels[ n.LevelKey ], SpecialKey = n.SpecialKey is null ? null : specials[ n.SpecialKey ] } ) ]
				} ) ]
			};
		} ) ];
	}
}

public record ProgramLevel
{
	/// <summary>"L3": links weekly hours cells and bookings to the level; never changes once the level is saved.</summary>
	public required string Key { get; init; }
	public string? DataValueKey { get; init; }
	public required string Name { get; init; }
	public string? MediumName { get; init; }
	public string? ShortName { get; init; }
	public string? Description { get; init; }
}

public record ProgramSchedule
{
	/// <summary>"S2": never changes once the schedule is saved; bookings and usage tracking find it by this. Empty only until <see cref="SiteProgram.Rekey"/>.</summary>
	public string Key { get; init; } = "";
	public required string Name { get; init; }
	/// <summary>A markdown list added to the end of the program's Notes while this schedule shows.</summary>
	public string? TakeNote { get; init; }
	public List<ProgramSession> Sessions { get; init; } = [];
	public List<HoursRow> Hours { get; init; } = [];
}

public record ProgramSession
{
	public required string Name { get; init; }
	public List<DateRange> Ranges { get; init; } = [];
	public List<DateRange> Skips { get; init; } = [];
	/// <summary>Weekly and special day classes this session doesn't hold; the next session holds them again unless it lists them too.</summary>
	public List<ClassSlot> NotHeld { get; init; } = [];
	public string? Notes { get; init; }

	/// <param name="specialKey">The special day's "D7"; null for a weekly class.</param>
	public bool Holds( string? specialKey, string levelKey, DayOfWeek day, TimeOnly start ) =>
		!NotHeld.Any( n => n.SpecialKey == specialKey && n.LevelKey == levelKey && n.Day == day && n.Start == start );
}

/// <summary>One class: a level's time starting at <see cref="Start"/> on <see cref="Day"/>, weekly or on a special day.</summary>
public record ClassSlot
{
	/// <summary>The special day's "D7"; null for a weekly class.</summary>
	public string? SpecialKey { get; init; }
	public required string LevelKey { get; init; }
	public DayOfWeek Day { get; init; }
	public TimeOnly Start { get; init; }
}

public record DateRange
{
	public DateOnly First { get; init; }
	public DateOnly Last { get; init; }
}

/// <summary>One row of a schedule's weekly hours, named from its days, or a special day named by its label.</summary>
public record HoursRow
{
	/// <summary>A special day's "D7", which bookings find it by; null on a weekly row.</summary>
	public string? Key { get; init; }
	/// <summary>Exactly one day on a special day.</summary>
	public List<DayOfWeek> Days { get; init; } = [];
	/// <summary>A special day's name ("Saturday Afternoon Live"), listed after the weekly rows; null on a weekly row.</summary>
	public string? Label { get; init; }
	/// <summary>Only the levels with times on these days.</summary>
	public List<HoursCell> Cells { get; init; } = [];

	/// <summary>Weekly rows by their first day (Monday first), then special days by day and label.</summary>
	public static IEnumerable<HoursRow> InOrder( IEnumerable<HoursRow> rows ) => rows
		.OrderBy( r => r.Label is not null )
		.ThenBy( r => r.Days.Count == 0 ? 7 : r.Days.Min( d => ( (int)d + 6 ) % 7 ) )
		.ThenBy( r => r.Label, StringComparer.OrdinalIgnoreCase );

	/// <returns>The rows without the classes <paramref name="session"/> doesn't hold, a weekly row split by day where its days differ; the rows as they are with no session.</returns>
	public static IEnumerable<HoursRow> Held( IEnumerable<HoursRow> rows, ProgramSession? session )
	{
		if ( session is null || session.NotHeld.Count == 0 ) return rows;

		return rows.SelectMany( row => row.Days
			.GroupBy( day => string.Join( ",", session.NotHeld.Where( n => n.Day == day && n.SpecialKey == row.Key ).Select( n => $"{n.LevelKey}@{n.Start:HHmm}" ).Order() ) )
			.Select( days => row with
			{
				Days = [ .. days ],
				Cells = [ .. row.Cells.Select( c => c with { Times = [ .. c.Times.Where( t => session.Holds( row.Key, c.LevelKey, days.First(), t.Start ) ) ] } ) ]
			} ) );
	}

	/// <returns>"Monday" for one day, else e.g. "Mon-Thu" or "Mon, Wed".</returns>
	public static string NameOf( IEnumerable<DayOfWeek> days )
	{
		var list = days.Distinct().ToList();
		if ( list.Count == 1 ) return list[ 0 ].ToString();

		var flags = list.Aggregate( RateDays.None, ( all, d ) => all | (RateDays)( 1 << ( ( (int)d + 6 ) % 7 ) ) );
		return RateWindow.DayList( flags );
	}
}

public record HoursCell
{
	public required string LevelKey { get; init; }
	public List<TimeRange> Times { get; init; } = [];
}

public record TimeRange
{
	public TimeOnly Start { get; init; }
	public TimeOnly End { get; init; }
}
