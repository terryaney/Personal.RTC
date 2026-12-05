using Rtc.Web.Pages.Home;

namespace Rtc.Web.Pages.Courts;

/// <summary>Court Availability's week strip: Monday to Sunday of the chosen day, with ‹ › to the week before or after (RTC-04).</summary>
public static class WeekStrip
{
	public static readonly DateOnly FirstDate = DateOnly.MinValue;
	// NextOpen advances one day past its last checked date.
	public static readonly DateOnly LastDate = DateOnly.MaxValue.AddDays( -HomeHero.LookAheadDays - 1 );

	/// <param name="Href">App-relative; null when the day can't be picked.</param>
	public sealed record Day( DateOnly Date, string? Href, bool IsToday, bool IsSelected );

	/// <param name="PreviousHref">The same weekday a week earlier, or today; null when this week holds today.</param>
	/// <param name="NextHref">The same weekday a week later, or the last day that can be picked; null when this week holds it.</param>
	public sealed record View( IReadOnlyList<Day> Days, string? PreviousHref, string? NextHref );

	/// <param name="windowDays">How many days past today the public can pick (<see cref="Site.BookingWindowDays"/>).</param>
	/// <param name="staff">Staff can pick any day, before today too.</param>
	public static View For( string siteCode, DateOnly selected, DateOnly today, int windowDays, bool staff = false, string? view = null )
	{
		var first = staff ? FirstDate : today;
		var last = staff ? LastDate : today.AddDays( windowDays );
		var monday = Monday( selected );
		string Link( DateOnly date ) => Path( siteCode, date, today, view );
		string? Href( DateOnly date ) => date < first || date > last ? null : Link( date );

		return new View(
			[ .. Enumerable.Range( 0, 7 ).Select( k => monday.AddDays( k ) ).Select( d => new Day( d, Href( d ), d == today, d == selected ) ) ],
			monday > Monday( first ) ? Link( Max( selected.AddDays( -7 ), first ) ) : null,
			monday.AddDays( 7 ) <= last ? Link( Min( selected.AddDays( 7 ), last ) ) : null
		);
	}

	public static string Path( string siteCode, DateOnly date, DateOnly today, string? view = null )
	{
		var path = $"~/courts/{siteCode}{( view is null ? "" : $"/{view}" )}";
		if ( date != today ) path += $"?date={date:yyyy-MM-dd}";
		return path;
	}

	public static DateOnly Monday( DateOnly date ) => date.AddDays( -( ( (int)date.DayOfWeek + 6 ) % 7 ) );

	private static DateOnly Max( DateOnly a, DateOnly b ) => a > b ? a : b;

	private static DateOnly Min( DateOnly a, DateOnly b ) => a < b ? a : b;
}
