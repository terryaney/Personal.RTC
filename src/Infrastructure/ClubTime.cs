namespace Rtc.Web.Infrastructure;

/// <summary>The club's local time (America/Chicago), which every stored date and time uses.</summary>
public static class ClubTime
{
	// Windows without ICU (Server 2016 and older) can't resolve IANA ids, so fall back to the Windows id.
	private static readonly TimeZoneInfo zone = TimeZoneInfo.TryFindSystemTimeZoneById( "America/Chicago", out var iana ) ? iana
		: TimeZoneInfo.FindSystemTimeZoneById( "Central Standard Time" );

	public static DateTime Now( TimeProvider time ) => TimeZoneInfo.ConvertTimeFromUtc( time.GetUtcNow().UtcDateTime, zone );

	public static DateOnly Today( TimeProvider time ) => DateOnly.FromDateTime( Now( time ) );

	/// <returns>The Monday that starts the date's week.</returns>
	public static DateOnly Monday( DateOnly date ) => date.AddDays( -( ( (int)date.DayOfWeek + 6 ) % 7 ) );

	public static DateTimeOffset ToUtc( DateTime clubTime ) => new( TimeZoneInfo.ConvertTimeToUtc( DateTime.SpecifyKind( clubTime, DateTimeKind.Unspecified ), zone ) );
}
