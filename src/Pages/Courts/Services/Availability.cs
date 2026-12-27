namespace Rtc.Web.Pages.Courts;

/// <summary>The 60-Min and 90-Min Reservations lines: Home's hero and Court Availability (RTC-04).</summary>
public static class Availability
{
	public static readonly IReadOnlyList<int> Lengths = [ 60, 90 ];

	/// <param name="Count">How many reservations of the column's length could still start then; never 0.</param>
	/// <param name="Start">Minutes after midnight.</param>
	/// <param name="Times">"4pm-5pm".</param>
	public sealed record StartTime( int Count, int Start, string Times );

	/// <param name="Starts">The next three start times with a reservation free; empty when none are left that day.</param>
	public sealed record Column( int Minutes, IReadOnlyList<StartTime> Starts );

	/// <param name="Bookable">Each line is a button that opens the booking dialog.</param>
	/// <param name="Link">Home's hero for a sign-in that books: each line links to this Court Availability page, which opens the dialog at that start.</param>
	public sealed record Lines( IReadOnlyList<Column> Columns, bool Bookable, string? Link = null );

	/// <param name="from">The time of day to start looking from, on whichever date <paramref name="day"/> is; rounded up to a half hour.</param>
	/// <returns>The 60-min and 90-min columns; empty when the site is closed that day.</returns>
	public static IReadOnlyList<Column> Columns( CourtDay day, TimeOnly from )
	{
		if ( !day.Hours.IsOpen ) return [];

		var closes = day.Hours.Ranges.Max( r => Minutes( r.Closes ) );
		var first = (int)Math.Ceiling( Minutes( from ) / (double)CourtDay.SlotMinutes ) * CourtDay.SlotMinutes;

		return [ .. Lengths.Select( minutes =>
		{
			var starts = new List<StartTime>();

			for ( var start = first; starts.Count < 3 && start + minutes <= closes; start += CourtDay.SlotMinutes )
			{
				var count = CourtDay.Capacity( day, new TimeOnly( start / 60, start % 60 ), minutes );
				if ( count == 0 ) continue;

				starts.Add( new StartTime( count, start, $"{Short( start )}-{Short( start + minutes )}" ) );
			}

			return new Column( minutes, starts );
		} ) ];
	}

	/// <returns>"4pm", "4:30pm".</returns>
	public static string Short( int minutes )
	{
		var hour = minutes / 60 % 24;
		var minute = minutes % 60;
		var clock = ( hour + 11 ) % 12 + 1;

		return $"{clock}{( minute == 0 ? "" : $":{minute:00}" )}{( hour < 12 ? "am" : "pm" )}";
	}

	private static int Minutes( TimeOnly time ) => time.Hour * 60 + time.Minute;
}
