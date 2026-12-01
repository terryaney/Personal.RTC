using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.Home;

/// <summary>Two Sites, One Club: each site's photo, summary and facts, Indoor first (RTC-07).</summary>
public static class SiteCards
{
	/// <param name="SummaryHtml">The site's Summary, rendered.</param>
	/// <param name="PhotoUrl">App-relative; null with no Site Photo.</param>
	/// <param name="Hours">"Daily 8:00am-10:00pm", from the season covering today, else the next one; null with neither.</param>
	/// <param name="Season">That season's dates, "Sep 1 - May 31".</param>
	/// <param name="CourtTime">"Court Time $24/hr · Prime Time $30/hr"; empty hides the row. Set by the page, which reads the values (pattern 19).</param>
	/// <param name="GuestFee">"$10"; empty hides the row. Set by the page, like <paramref name="CourtTime"/>.</param>
	/// <param name="PhotoFocus">The photo's <see cref="MediaFile.Focus"/>.</param>
	public sealed record Card( string Code, string Name, string ShortName, string SummaryHtml, string? PhotoUrl, string? Address, string? Phone, string? PhoneHref, string? MapUrl, string? Hours, string? Season, string CourtTime = "", string GuestFee = "", int? PhotoFocus = null );

	/// <param name="sites">Indoor, then Outdoor.</param>
	public static async Task<IReadOnlyList<Card>> LoadAsync( RtcDbContext db, IReadOnlyList<Site> sites, IReadOnlyDictionary<string, string?> values, string pathBase, DateOnly today )
	{
		var seasons = await db.SiteSeasons.AsNoTracking().Where( s => s.LastDate >= today ).OrderBy( s => s.FirstDate ).ToListAsync();
		var seasonIds = seasons.Select( s => s.Id ).ToList();
		var hours = ( await db.SeasonHours.AsNoTracking().Where( h => seasonIds.Contains( h.SeasonId ) ).ToListAsync() ).ToLookup( h => h.SeasonId );

		return [ .. sites.Select( site =>
		{
			var season = seasons.FirstOrDefault( s => s.SiteId == site.Id );

			return new Card(
				site.Code,
				site.Name,
				PublicLayout.ShortName( site ),
				StaffText.Render( site.Summary, values, false, pathBase ).Html,
				site.Photo is { IsDeleted: false } photo ? $"~/{photo.FilePath}" : null,
				site.Address?.Replace( "\n", ", " ),
				site.Phone,
				PublicLayout.PhoneHref( site.Phone ),
				site.MapUrl,
				season is null ? null : Weekly( hours[ season.Id ] ),
				season is null ? null : $"{season.FirstDate:MMM d} - {season.LastDate:MMM d}",
				PhotoFocus: site.Photo is { IsDeleted: false } focused ? focused.Focus : null
			);
		} ) ];
	}

	/// <returns>"Daily 8:00am-10:00pm", or each set of days with the same hours: "Mon-Thu 9:00am-12:00pm, 5:00pm-9:00pm · Fri 9:00am-12:00pm".</returns>
	private static string? Weekly( IEnumerable<SeasonHours> rows )
	{
		var byDay = rows
			.GroupBy( h => h.Weekday )
			.Select( g => new { Day = g.Key, Times = SiteHours.Format( g.OrderBy( h => h.Opens ).Select( h => new SiteHours.Range( h.Opens, h.Closes ) ) ) } )
			.ToList();

		if ( byDay.Count == 0 ) return null;

		var sets = byDay
			.GroupBy( d => d.Times )
			.Select( g => new
			{
				Days = g.Aggregate( RateDays.None, ( all, d ) => all | (RateDays)( 1 << ( ( (int)d.Day + 6 ) % 7 ) ) ),
				Times = g.Key
			} )
			.OrderBy( s => (int)s.Days & -(int)s.Days );

		return string.Join( " · ", sets.Select( s => s.Days == AllWeek ? $"Daily {s.Times}" : $"{RateWindow.DayList( s.Days )} {s.Times}" ) );
	}

	private const RateDays AllWeek = RateDays.Monday | RateDays.Tuesday | RateDays.Wednesday | RateDays.Thursday | RateDays.Friday | RateDays.Saturday | RateDays.Sunday;
}
