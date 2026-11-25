using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Infrastructure;

/// <summary>Which site's programs the public site shows first: staff pick Indoor or Outdoor, or Auto follows the sites' Registration Opens dates (RTC-01).</summary>
public static class CurrentSeason
{
	public const int LeadDays = 14;

	/// <param name="From">The day Auto makes the site current: <see cref="LeadDays"/> before <paramref name="Opens"/>.</param>
	public sealed record Turn( string SiteCode, string SiteName, DateOnly Opens, DateOnly From );

	/// <returns>Each site with a Registration Opens date, earliest turn first.</returns>
	public static IReadOnlyList<Turn> Turns( IEnumerable<Site> sites ) =>
		[ .. sites.Where( s => s.RegistrationOpens is not null )
			.Select( s => new Turn( s.Code, s.Name, s.RegistrationOpens!.Value, s.RegistrationOpens.Value.AddDays( -LeadDays ) ) )
			.OrderBy( t => t.From ) ];

	/// <returns>The site whose turn came last on or before <paramref name="today"/>; before every turn, the latest one (last season's order repeats); with no dates, Indoor.</returns>
	public static string Auto( IReadOnlyList<Turn> turns, DateOnly today ) =>
		turns.Where( t => t.From <= today ).MaxBy( t => t.From )?.SiteCode ?? turns.MaxBy( t => t.From )?.SiteCode ?? "indoor";

	/// <returns>The site staff picked, else Auto's for <paramref name="today"/>.</returns>
	public static async Task<string> TodayAsync( RtcDbContext db, IReadOnlyList<Site> sites, DateOnly today )
	{
		var pickedId = await db.ClubSettings.Select( s => s.CurrentSeasonSiteId ).SingleOrDefaultAsync();

		return sites.FirstOrDefault( s => s.Id == pickedId )?.Code ?? Auto( Turns( sites ), today );
	}
}
