using System.Globalization;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Courts;

/// <summary>The drop-in list under the 60/90-Min lines on Home's hero and Court Availability: Upcoming Drop Ins for members and the public, Today's Drop Ins for staff, and both in one list for staff who are also members.</summary>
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
	/// <param name="Title">"Upcoming Drop Ins", or "Today's Drop Ins" for staff.</param>
	public sealed record View( string SiteCode, IReadOnlyList<Item> Items, string? Call, string Title );

	/// <summary>Members and the public see at most this many upcoming drop-ins.</summary>
	public const int Shown = 4;

	/// <summary>Members and the public see drop-ins starting within this many days of now.</summary>
	public const int AheadDays = 7;

	public const string UpcomingTitle = "Upcoming Drop Ins";
	public const string TodayTitle = "Today's Drop Ins";

	/// <param name="self">The staff member's own membership; null when they aren't a member.</param>
	/// <returns>Every drop-in class at the site today, ended ones too, each offering Record Who Showed Up; for a member of the site, also I Am Coming and the upcoming classes.</returns>
	public static async Task<View> StaffAsync( RtcDbContext db, Site site, DateTime now, MemberBookings.Status? self )
	{
		var day = await CourtDay.LoadAsync( db, site, DateOnly.FromDateTime( now ) );
		if ( self is not { SiteMember: true } ) return new View( site.Code, For( day, CourtSchedule.Public( day ), null, null, true ), null, TodayTitle );

		var today = For( day, await MemberBookings.ItemsAsync( db, day, site, self, now ), null, null, true );
		var upcoming = await UpcomingAsync( db, site, now, self, null );

		return upcoming with { Items = [ .. today, .. upcoming.Items.Where( i => today.All( t => t.BookingId != i.BookingId ) ) ] };
	}

	/// <param name="member">Someone signed in who is a member: each class offers I Am Coming or I Have to Cancel; null for the public.</param>
	/// <param name="call">The public's phone icon; null for members.</param>
	/// <returns>The next <see cref="Shown"/> drop-in classes at the site that haven't started and start within <see cref="AheadDays"/>, soonest first.</returns>
	public static async Task<View> UpcomingAsync( RtcDbContext db, Site site, DateTime now, MemberBookings.Status? member, string? call )
	{
		var today = DateOnly.FromDateTime( now );
		var time = TimeOnly.FromDateTime( now );
		var last = today.AddDays( AheadDays );

		var dates = await db.Bookings.AsNoTracking()
			.Where( b => b.SiteId == site.Id && !b.MovedInside && b.Type == BookingType.Program && b.SiteProgram != null && b.SiteProgram.RecordDropInNames
				&& b.Date >= today && b.Date <= last && ( b.Date > today || b.Start > time ) && ( b.Date < last || b.Start < time ) )
			.Select( b => b.Date )
			.Distinct()
			.OrderBy( d => d )
			.ToListAsync();

		var shown = new List<Item>();

		foreach ( var date in dates )
		{
			var day = await CourtDay.LoadAsync( db, site, date );
			var items = member is null ? CourtSchedule.Public( day ) : await MemberBookings.ItemsAsync( db, day, site, member, now );
			shown.AddRange( For( day, items, date == today ? time : null, date == last ? time : null, false ) );
			if ( shown.Count >= Shown ) break;
		}

		return new View( site.Code, [ .. shown.Take( Shown ) ], call, UpcomingTitle );
	}

	/// <param name="after">Leaves out classes starting at or before it; null for none.</param>
	/// <param name="before">Leaves out classes starting at or after it; null for none.</param>
	/// <param name="names">Staff: each class offers Record Who Showed Up.</param>
	private static IReadOnlyList<Item> For( CourtDay day, IReadOnlyList<CourtSchedule.Item> items, TimeOnly? after, TimeOnly? before, bool names )
	{
		var players = day.Bookings.Where( b => b.DropIn ).GroupBy( b => b.BookingId ).ToDictionary( g => g.Key, g => g.First() );

		return [ .. items.Where( i => i.DropIn ).GroupBy( i => i.BookingId )
			.Select( g => ( First: g.First(), Start: g.Min( i => i.Start ), End: g.Max( i => i.End ) ) )
			.Where( b => ( after is null || b.Start > after ) && ( before is null || b.Start < before ) )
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
