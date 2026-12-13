namespace Rtc.Web.Infrastructure;

/// <summary>The club's local time (America/Chicago), which every stored date and time uses.</summary>
public static class ClubTime
{
	private static readonly TimeZoneInfo zone = TimeZoneInfo.FindSystemTimeZoneById( "America/Chicago" );

	public static DateTime Now( TimeProvider time ) => TimeZoneInfo.ConvertTimeFromUtc( time.GetUtcNow().UtcDateTime, zone );

	public static DateOnly Today( TimeProvider time ) => DateOnly.FromDateTime( Now( time ) );

	public static DateTimeOffset ToUtc( DateTime clubTime ) => new( TimeZoneInfo.ConvertTimeToUtc( DateTime.SpecifyKind( clubTime, DateTimeKind.Unspecified ), zone ) );
}
