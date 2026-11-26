namespace Rtc.Web.Pages.Events;

/// <summary>How the Events pages word a date's days.</summary>
public static class EventWhen
{
	/// <param name="Days">"Jun 19–21", "Jun 30 – Jul 2"; with the year when <c>Flag</c> was asked for it.</param>
	/// <param name="Weekdays">"Saturday", "Friday to Sunday".</param>
	public sealed record Flag( string Days, string Weekdays, bool IsPast );

	public static Flag FlagFor( EventList.Dated date, bool withYear = false ) => new(
		withYear ? Admin.Events.EventDates.Text( date.First, date.Last ) : Days( date.First, date.Last ),
		date.First == date.Last ? $"{date.First:dddd}" : $"{date.First:dddd} to {date.Last:dddd}",
		date.IsPast
	);

	/// <returns>"Jun 19", "Jun 19–21", "Jun 30 – Jul 2".</returns>
	public static string Days( DateOnly first, DateOnly last ) =>
		first == last ? $"{first:MMM d}"
		: first.Month == last.Month && first.Year == last.Year ? $"{first:MMM d}–{last.Day}"
		: $"{first:MMM d} – {last:MMM d}";

	/// <returns>"On now", "Tomorrow" or "In 9 days" within 30 days of the start; null otherwise.</returns>
	public static string? Soon( EventList.Dated date, DateOnly today )
	{
		if ( date.Status == EventList.Status.Now ) return "On now";
		if ( date.IsPast ) return null;

		var days = date.First.DayNumber - today.DayNumber;

		return days switch
		{
			1 => "Tomorrow",
			<= 30 => $"In {days} days",
			_ => null
		};
	}

	/// <returns>True once the entry deadline has passed; false with none.</returns>
	public static bool EntriesClosed( EventOccurrence occurrence, DateOnly today ) => occurrence.EntryDeadline < today;
}
