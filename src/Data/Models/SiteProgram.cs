namespace Rtc.Web.Data;

public enum ProgramMembership { Required, NotRequired, SomeLevels }

public class SiteProgram
{
	public int Id { get; set; }
	public int SiteId { get; set; }
	public Site Site { get; set; } = null!;
	public int ProgramFamilyId { get; set; }
	public ProgramFamily ProgramFamily { get; set; } = null!;
	public string? Variant { get; set; }
	public required string Name { get; set; }
	public string? ListName { get; set; }
	public string? Lede { get; set; }
	public string? CostText { get; set; }
	public int? PriceCents { get; set; }
	public string? PriceUnit { get; set; }
	public DateOnly? RegistrationDate { get; set; }
	public string? RegistrationText { get; set; }
	public ProgramMembership? Membership { get; set; }
	public string? MembershipNote { get; set; }
	/// <summary>Null means the site's phone.</summary>
	public string? RegisterPhone { get; set; }
	public List<ProgramLevel> Levels { get; set; } = [];
	public List<ProgramSession> Sessions { get; set; } = [];
	public List<Timetable> Timetables { get; set; } = [];
	public string? Notes { get; set; }
	public int Sort { get; set; }
	public bool Active { get; set; }
}

public record ProgramLevel
{
	public required string Key { get; init; }
	public required string Name { get; init; }
	public string? Description { get; init; }
}

public record ProgramSession
{
	public required string Name { get; init; }
	public List<DateRange> Ranges { get; init; } = [];
	public List<DateRange> Skips { get; init; } = [];
	public string? Note { get; init; }
}

public record DateRange
{
	public DateOnly First { get; init; }
	public DateOnly Last { get; init; }
}

public record Timetable
{
	public string? Title { get; init; }
	public List<TimetableColumn> Columns { get; init; } = [];
	public List<TimetableRow> Rows { get; init; } = [];
}

public record TimetableColumn
{
	public required string Label { get; init; }
	public string? LevelKey { get; init; }
}

public record TimetableRow
{
	public required string Label { get; init; }
	public List<DayOfWeek> Days { get; init; } = [];
	/// <summary>One entry per column.</summary>
	public List<TimetableCell> Cells { get; init; } = [];
}

public record TimetableCell
{
	public List<TimeRange> Times { get; init; } = [];
}

public record TimeRange
{
	public TimeOnly Start { get; init; }
	public TimeOnly End { get; init; }
}
