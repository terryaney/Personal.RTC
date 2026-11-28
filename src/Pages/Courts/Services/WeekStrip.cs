namespace Rtc.Web.Pages.Courts;

/// <summary>Court Availability's week strip: Monday to Sunday of the chosen day, with ‹ › to the week before or after (RTC-04).</summary>
public static class WeekStrip
{
	/// <param name="Href">App-relative; null when the day can't be picked.</param>
	public sealed record Day( DateOnly Date, string? Href, bool IsToday, bool IsSelected );

	/// <param name="PreviousHref">The same weekday a week earlier, or today; null when this week holds today.</param>
	/// <param name="NextHref">The same weekday a week later, or the last day that can be picked; null when this week holds it.</param>
	public sealed record View( IReadOnlyList<Day> Days, string? PreviousHref, string? NextHref );

	/// <param name="windowDays">How many days past today can be picked (<see cref="Site.BookingWindowDays"/>).</param>
	public static View For( string siteCode, DateOnly selected, DateOnly today, int windowDays )
	{
		var last = today.AddDays( windowDays );
		var monday = Monday( selected );
		string? Href( DateOnly date ) => date < today || date > last ? null : Path( siteCode, date, today );

		return new View(
			[ .. Enumerable.Range( 0, 7 ).Select( k => monday.AddDays( k ) ).Select( d => new Day( d, Href( d ), d == today, d == selected ) ) ],
			monday > Monday( today ) ? Path( siteCode, Max( selected.AddDays( -7 ), today ), today ) : null,
			monday.AddDays( 7 ) <= last ? Path( siteCode, Min( selected.AddDays( 7 ), last ), today ) : null
		);
	}

	/// <returns>"~/courts/indoor", with "?date=2026-12-02" for a day other than today.</returns>
	public static string Path( string siteCode, DateOnly date, DateOnly today ) =>
		date == today ? $"~/courts/{siteCode}" : $"~/courts/{siteCode}?date={date:yyyy-MM-dd}";

	public static DateOnly Monday( DateOnly date ) => date.AddDays( -( ( (int)date.DayOfWeek + 6 ) % 7 ) );

	private static DateOnly Max( DateOnly a, DateOnly b ) => a > b ? a : b;

	private static DateOnly Min( DateOnly a, DateOnly b ) => a < b ? a : b;
}
