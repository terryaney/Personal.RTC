using Rtc.Web.Pages.Home;

namespace Rtc.Web.Pages.Sites;

/// <summary>A site page's status line: open today with its hours, or why it's closed and where to play instead (RTC-01).</summary>
public static class SiteToday
{
	/// <param name="Path">App-relative.</param>
	/// <param name="Hours">"8:00am–10:00pm".</param>
	public sealed record OtherSite( string Name, string Path, string Hours );

	/// <param name="Status">"Open today", "Closed today · reopens tomorrow 8:00am", "Closed for the season".</param>
	/// <param name="Hours">Today's open times when open; null when closed.</param>
	/// <param name="CourtsPath">The site's courts page by Home's 14-day rule; null otherwise.</param>
	/// <param name="Other">When closed, the other site if it's open today; null otherwise.</param>
	public sealed record View( bool IsOpen, string Status, string? Hours, string? CourtsPath, OtherSite? Other );

	/// <param name="hours">Covering today to <see cref="HomeHero.LookAheadDays"/> ahead.</param>
	public static View For( Site site, IReadOnlyList<Site> sites, SiteHours hours, DateOnly today )
	{
		var day = hours.For( site.Id, today );
		var reopens = day.IsOpen ? today : HomeHero.NextOpen( hours, site.Id, today );
		var courts = reopens?.AddDays( -HomeHero.CourtsLeadDays ) <= today ? HomeHero.CourtsPath( site.Code ) : null;

		if ( day.IsOpen ) return new View( true, "Open today", SiteHours.Format( day.Ranges ), courts, null );

		var other = sites
			.Where( s => s.Id != site.Id )
			.Select( s => ( Site: s, Day: hours.For( s.Id, today ) ) )
			.FirstOrDefault( s => s.Day.IsOpen );

		return new View(
			false,
			HomeHero.Status( day, reopens is { } date ? hours.For( site.Id, date ) : null, today ),
			null,
			courts,
			other.Site is null ? null : new OtherSite( other.Site.Name, $"~/{other.Site.Code}", SiteHours.Format( other.Day.Ranges ) )
		);
	}
}
