using System.Globalization;

namespace Rtc.Web.Pages.Courts;

/// <summary>Upcoming Drop Ins under the 60/90-Min lines on Home's hero and Court Availability: a shortcut to a day's drop-in classes that haven't ended, and for staff the ended ones too.</summary>
public static class UpcomingDropIns
{
	/// <param name="Day">"Sun".</param>
	/// <param name="Date">"Dec 20", shown after <paramref name="Day"/> on phones.</param>
	/// <param name="Times">"2:30pm-4pm".</param>
	/// <param name="Spots">"3 of 12 spots filled", or "3 signed up" without a Maximum Drop-Ins.</param>
	/// <param name="Attend">As <see cref="CourtSchedule.Item.Attend"/>.</param>
	/// <param name="Names">Staff: the people icon opens Record Who Showed Up.</param>
	public sealed record Item( int BookingId, string Title, string Day, string Date, string Times, string Spots, string? Attend, bool AttendCounts, bool Names );

	/// <param name="Call">The public's phone icon, the site's <c>tel:</c> link; null for staff and members.</param>
	/// <param name="SiteCode">Each icon carries its site's URLs, so Home's one dialog serves both sites.</param>
	public sealed record View( string SiteCode, IReadOnlyList<Item> Items, string? Call );

	/// <param name="items">The schedule's items for whoever is looking (staff, member or public).</param>
	/// <param name="names">Staff who may record who showed up today: ended drop-ins stay listed.</param>
	public static IReadOnlyList<Item> For( CourtDay day, IReadOnlyList<CourtSchedule.Item> items, TimeOnly now, bool names )
	{
		var players = day.Bookings.Where( b => b.DropIn ).GroupBy( b => b.BookingId ).ToDictionary( g => g.Key, g => g.First() );

		return [ .. items.Where( i => i.DropIn ).GroupBy( i => i.BookingId )
			.Select( g => ( First: g.First(), Start: g.Min( i => i.Start ), End: g.Max( i => i.End ) ) )
			.Where( b => names || b.End > now )
			.OrderBy( b => b.Start ).ThenBy( b => b.First.Title )
			.Select( b => new Item(
				b.First.BookingId,
				b.First.Title,
				day.Date.ToString( "ddd", CultureInfo.InvariantCulture ),
				day.Date.ToString( "MMM d", CultureInfo.InvariantCulture ),
				OpenTimes.Range( Minutes( b.Start ), Minutes( b.End ) ),
				players.TryGetValue( b.First.BookingId, out var view ) ? view.Spots ?? $"{view.Players} signed up" : "",
				b.First.Attend,
				b.First.AttendCounts,
				names
			) ) ];
	}

	private static int Minutes( TimeOnly time ) => time.Hour * 60 + time.Minute;
}
