namespace Rtc.Web.Pages.Admin.Events;

public static class EventDates
{
	/// <returns>"Jun 19, 2026", "Jun 19–21, 2026", "Jun 30 – Jul 2, 2026" or "Dec 30, 2026 – Jan 2, 2027"; empty with no first date.</returns>
	public static string Text( DateOnly? first, DateOnly? last )
	{
		if ( first is not { } start ) return "";

		var end = last ?? start;

		return end == start ? $"{start:MMM d, yyyy}"
			: start.Year != end.Year ? $"{start:MMM d, yyyy} – {end:MMM d, yyyy}"
			: start.Month != end.Month ? $"{start:MMM d} – {end:MMM d, yyyy}"
			: $"{start:MMM d}–{end.Day}, {end.Year}";
	}

	/// <returns>True once the event's last day (or its only day) is before <paramref name="today"/>; an undated event hasn't ended.</returns>
	public static bool HasEnded( DateOnly? first, DateOnly? last, DateOnly today ) => ( last ?? first ) < today;
}
