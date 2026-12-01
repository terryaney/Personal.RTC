using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.Home;

/// <summary>The Home page's schedule alert lines: every schedule exception, from a week before its first day through its last.</summary>
public static class ScheduleAlerts
{
	public const int LeadDays = 7;

	/// <returns>Soonest first.</returns>
	public static async Task<IReadOnlyList<WhatsNewBuilder.BannerLine>> LoadAsync( RtcDbContext db, IReadOnlyList<Site> sites, DateOnly today )
	{
		var until = today.AddDays( LeadDays );

		var exceptions = await db.SiteExceptions.AsNoTracking()
			.Where( e => !e.IsDeleted && e.LastDate >= today && e.FirstDate <= until )
			.OrderBy( e => e.FirstDate ).ThenBy( e => e.SiteId )
			.ToListAsync();

		return [ .. exceptions.Select( e => new WhatsNewBuilder.BannerLine( Title( sites.Single( s => s.Id == e.SiteId ), e, today ), Text( e ), null, null, false ) ) ];
	}

	/// <returns>"Indoor Courts Closed Today", "Outdoor Courts Closed Thursday, Dec 25, 1pm-5pm", "Indoor Special Hours Dec 24: 8am-2pm".</returns>
	public static string Title( Site site, SiteException exception, DateOnly today )
	{
		var name = PublicLayout.ShortName( site );
		var when = When( exception.FirstDate, exception.LastDate, today );
		var times = exception.Opens is { } opens && exception.Closes is { } closes ? $"{Clock( opens )}-{Clock( closes )}" : null;

		return exception.Kind switch
		{
			SiteExceptionKind.Special => $"{name} Special Hours {when}{( times is null ? "" : $": {times}" )}",
			SiteExceptionKind.Extra => $"{name} Extra Hours {when}{( times is null ? "" : $": {times}" )}",
			_ => $"{name} Courts Closed {when}{( times is null ? "" : $", {times}" )}"
		};
	}

	/// <returns>The Reason; null without one.</returns>
	public static string? Text( SiteException exception ) => string.IsNullOrWhiteSpace( exception.Reason ) ? null : exception.Reason;

	/// <returns>"Today", "Tomorrow", "Thursday, Dec 25", "Dec 24-26", "Dec 30 - Jan 2".</returns>
	public static string When( DateOnly first, DateOnly last, DateOnly today )
	{
		if ( first == last )
		{
			return first == today ? "Today"
				: first == today.AddDays( 1 ) ? "Tomorrow"
				: first.ToString( "dddd, MMM d", CultureInfo.InvariantCulture );
		}

		return first.Month == last.Month && first.Year == last.Year
			? $"{first.ToString( "MMM d", CultureInfo.InvariantCulture )}-{last.Day}"
			: $"{first.ToString( "MMM d", CultureInfo.InvariantCulture )} - {last.ToString( "MMM d", CultureInfo.InvariantCulture )}";
	}

	/// <returns>"8am", "12:30pm".</returns>
	public static string Clock( TimeOnly time ) => time.ToString( time.Minute == 0 ? "htt" : "h:mmtt", CultureInfo.InvariantCulture ).ToLowerInvariant();
}
