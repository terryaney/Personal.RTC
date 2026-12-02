namespace Rtc.Web.Pages.Events;

/// <summary>How the Events pages word a date's days.</summary>
public static class EventWhen
{
	/// <param name="Days">"Jun 19-21", "Jun 30 - Jul 2"; with the year when <c>Flag</c> was asked for it.</param>
	/// <param name="Weekdays">"Saturday", "Friday to Sunday".</param>
	/// <param name="Times">"7:00-9:00pm", each day's; null with no set time.</param>
	public sealed record Flag( string Days, string Weekdays, bool IsPast, string? Times );

	public static Flag FlagFor( EventList.Dated date, bool withYear = false ) => new(
		withYear ? Admin.Events.EventDates.Text( date.First, date.Last ) : Days( date.First, date.Last ),
		date.First == date.Last ? $"{date.First:dddd}" : $"{date.First:dddd} to {date.Last:dddd}",
		date.IsPast,
		Admin.Events.EventDates.Times( date.Occurrence.StartTime, date.Occurrence.EndTime )
	);

	/// <param name="Days">"19", "19-21", "30-Jul 2".</param>
	/// <param name="IsLong">Sets <paramref name="Days"/> smaller so it fits the ball.</param>
	public sealed record Ball( string Month, string Days, bool IsLong );

	public static Ball BallFor( EventList.Dated date )
	{
		var days = date.First == date.Last ? $"{date.First.Day}"
			: date.First.Month == date.Last.Month ? $"{date.First.Day}-{date.Last.Day}"
			: $"{date.First.Day}-{date.Last:MMM d}";

		return new Ball( $"{date.First:MMM}", days, days.Length > 5 );
	}

	/// <returns>"Jun 19", "Jun 19-21", "Jun 30 - Jul 2".</returns>
	public static string Days( DateOnly first, DateOnly last ) =>
		first == last ? $"{first:MMM d}"
		: first.Month == last.Month && first.Year == last.Year ? $"{first:MMM d}-{last.Day}"
		: $"{first:MMM d} - {last:MMM d}";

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
