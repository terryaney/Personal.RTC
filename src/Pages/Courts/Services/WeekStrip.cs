namespace Rtc.Web.Pages.Courts;

/// <summary>Court Availability's week strip: Monday to Sunday of the chosen day, with ‹ › to the week before or after (RTC-04).</summary>
public static class WeekStrip
{
	/// <param name="Href">App-relative; null when the day can't be picked.</param>
	public sealed record Day( DateOnly Date, string? Href, bool IsToday, bool IsSelected );

	/// <param name="PreviousHref">The same weekday a week earlier, or today; null when this week holds today.</param>
	/// <param name="NextHref">The same weekday a week later, or the last day that can be picked; null when this week holds it.</param>
	public sealed record View( IReadOnlyList<Day> Days, string? PreviousHref, string? NextHref );

	/// <param name="windowDays">How many days past today the public can pick (<see cref="Site.BookingWindowDays"/>).</param>
	/// <param name="staff">Staff can pick any day, before today too.</param>
	/// <param name="view">"schedule" for the Full Schedule, kept on every link; null for Open Times.</param>
	public static View For( string siteCode, DateOnly selected, DateOnly today, int windowDays, bool staff = false, string? view = null )
	{
		var last = today.AddDays( windowDays );
		var monday = Monday( selected );
		string Link( DateOnly date ) => Path( siteCode, date, today, view );
		string? Href( DateOnly date ) => !staff && ( date < today || date > last ) ? null : Link( date );

		return new View(
			[ .. Enumerable.Range( 0, 7 ).Select( k => monday.AddDays( k ) ).Select( d => new Day( d, Href( d ), d == today, d == selected ) ) ],
			staff ? Link( selected.AddDays( -7 ) ) : monday > Monday( today ) ? Link( Max( selected.AddDays( -7 ), today ) ) : null,
			staff ? Link( selected.AddDays( 7 ) ) : monday.AddDays( 7 ) <= last ? Link( Min( selected.AddDays( 7 ), last ) ) : null
		);
	}

	/// <returns>"~/courts/indoor", "~/courts/indoor/schedule" for the Full Schedule, with "?date=2026-12-02" for a day other than today.</returns>
	public static string Path( string siteCode, DateOnly date, DateOnly today, string? view = null ) =>
		$"~/courts/{siteCode}{( view is null ? "" : $"/{view}" )}{( date == today ? "" : $"?date={date:yyyy-MM-dd}" )}";

	public static DateOnly Monday( DateOnly date ) => date.AddDays( -( ( (int)date.DayOfWeek + 6 ) % 7 ) );

	private static DateOnly Max( DateOnly a, DateOnly b ) => a > b ? a : b;

	private static DateOnly Min( DateOnly a, DateOnly b ) => a < b ? a : b;
}
