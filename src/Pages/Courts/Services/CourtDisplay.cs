using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Home;
using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.Courts;

/// <summary>The Court display (RTC-04): today's courts for a monitor at the desk, each as open and booked stretches from opening to close, with the players on reservations and private lessons and every PCT group's name.</summary>
public static class CourtDisplay
{
	/// <param name="Start">Minutes after midnight.</param>
	/// <param name="Kind">"open"; a booking's "member", "pct", "class", "private" or "closed"; or "closed" between two of the day's open ranges.</param>
	/// <param name="Title">Null while open.</param>
	/// <param name="Who">Lines under the title: a reservation's or lesson's players, "with {instructor}", or a Closed court's reason. Empty with none.</param>
	/// <param name="Display">A class's Court Display line; null otherwise.</param>
	/// <param name="Booking">The booking, so the script can tell when what's on now changes; null when not booked.</param>
	public sealed record Part( int Start, int End, string Kind, string? Title, IReadOnlyList<string> Who, string? Display, int? Booking );

	public sealed record Court( int Number, IReadOnlyList<Part> Parts );

	/// <param name="Name">"Indoor Courts".</param>
	/// <param name="Date">"Tuesday, December 1".</param>
	/// <param name="Day">"yyyy-MM-dd", so the script knows when a refresh brings a new day.</param>
	/// <param name="Now">Club time, minutes after midnight, when this was made; the script counts on from it.</param>
	/// <param name="Opens">The day's first opening, minutes after midnight; equals <paramref name="Closes"/> when closed all day.</param>
	/// <param name="Closed">"Closed Today" or "Closed for the Season" when the site doesn't open today; null when it does.</param>
	/// <param name="Next">"Open tomorrow 8am-10pm", "Open Saturday 8am-9pm", "Reopens May 16"; empty when no opening is known.</param>
	/// <param name="Preview">Staff picked the day or time (<c>?date=</c>, <c>?at=</c>): the header says so, and the refresh asks for the time the board has counted on to.</param>
	public sealed record View( string Name, string Date, string Day, int Now, int Opens, int Closes, string? Closed, string Next, IReadOnlyList<Court> Courts, bool Preview = false );

	/// <returns>Null for an unknown site.</returns>
	public static async Task<View?> LoadAsync( RtcDbContext db, string siteCode, DateTime now )
	{
		var site = await db.Sites.AsNoTracking().SingleOrDefaultAsync( s => s.Code == siteCode.ToLowerInvariant() );
		if ( site is null ) return null;

		var today = DateOnly.FromDateTime( now );
		var day = await CourtDay.LoadAsync( db, site, today );
		var hours = await SiteHours.LoadAsync( db, today, today.AddDays( HomeHero.LookAheadDays ) );
		var next = HomeHero.NextOpen( hours, site.Id, today ) is { } date ? hours.For( site.Id, date ) : null;

		var players = await db.Bookings.AsNoTracking()
			.Where( b => b.SiteId == site.Id && b.Date == today && ( b.Type == BookingType.Reservation || b.Type == BookingType.PrivateLesson ) )
			.Select( b => new { b.Id, Names = b.Players.OrderBy( p => p.Sort ).Select( p => p.Member.FirstName + " " + p.Member.LastName ).ToList() } )
			.ToDictionaryAsync( b => b.Id, b => string.Join( ", ", b.Names ) );
		var groups = await db.Bookings.AsNoTracking()
			.Where( b => b.SiteId == site.Id && b.Date == today && b.Type == BookingType.Pct && b.PctGroup != null )
			.Select( b => new { b.Id, b.PctGroup!.Name } )
			.ToDictionaryAsync( b => b.Id, b => b.Name );

		var ranges = day.Hours.Ranges.Select( r => ( Opens: Minutes( r.Opens ), Closes: Minutes( r.Closes ) ) ).ToList();
		var opens = ranges.Count == 0 ? 0 : ranges.Min( r => r.Opens );
		var closes = ranges.Count == 0 ? 0 : ranges.Max( r => r.Closes );

		return new View(
			$"{PublicLayout.Info( site ).ShortName} Courts",
			today.ToString( "dddd, MMMM d", CultureInfo.InvariantCulture ),
			today.ToString( "yyyy-MM-dd", CultureInfo.InvariantCulture ),
			now.Hour * 60 + now.Minute,
			opens,
			closes,
			day.Hours.IsOpen ? null : day.Hours.InSeason ? "Closed Today" : "Closed for the Season",
			NextText( next, today ),
			[ .. day.Courts.Select( number => new Court( number, Parts( day.Bookings.Where( b => b.Court == number ), ranges, players, groups ) ) ) ]
		);
	}

	/// <returns>The court's day from opening to close: its bookings, open time between them, and "closed" between two open ranges.</returns>
	private static List<Part> Parts( IEnumerable<PublicBookingView> bookings, List<(int Opens, int Closes)> ranges, Dictionary<int, string> players, Dictionary<int, string> groups )
	{
		var parts = new List<Part>();
		var booked = bookings.OrderBy( b => b.Start ).ToList();

		for ( var k = 0; k < ranges.Count; k++ )
		{
			var ( from, to ) = ranges[ k ];
			if ( k > 0 && ranges[ k - 1 ].Closes < from ) parts.Add( new Part( ranges[ k - 1 ].Closes, from, "closed", "Closed", [], null, null ) );

			var at = from;
			foreach ( var b in booked.Where( b => Minutes( b.Start ) < to && Minutes( b.End ) > from ) )
			{
				var start = Math.Max( Minutes( b.Start ), from );
				var end = Math.Min( Minutes( b.End ), to );
				if ( start > at ) parts.Add( Open( at, start ) );
				parts.Add( new Part( start, end, CourtSchedule.Kind( b.Type ), groups.GetValueOrDefault( b.BookingId ) ?? b.Label, Who( b, players.GetValueOrDefault( b.BookingId ) ), b.Display, b.BookingId ) );
				at = Math.Max( at, end );
			}

			if ( at < to ) parts.Add( Open( at, to ) );
		}

		return parts;

		static Part Open( int start, int end ) => new( start, end, "open", null, [], null, null );
	}

	private static List<string> Who( PublicBookingView b, string? players )
	{
		var who = new List<string>();
		if ( !string.IsNullOrEmpty( players ) ) who.Add( players );
		if ( b.Instructor is not null ) who.Add( $"with {b.Instructor}" );
		if ( b.Reason is not null ) who.Add( b.Reason );

		return who;
	}

	private static string NextText( SiteHours.Day? next, DateOnly today )
	{
		if ( next is null ) return "";

		var times = string.Join( ", ", next.Ranges.Select( r => OpenTimes.Range( Minutes( r.Opens ), Minutes( r.Closes ) ) ) );

		return ( next.Date.DayNumber - today.DayNumber ) switch
		{
			1 => $"Open tomorrow {times}",
			< 7 => $"Open {next.Date:dddd} {times}",
			_ => $"Reopens {next.Date.ToString( "MMMM d", CultureInfo.InvariantCulture )}"
		};
	}

	private static int Minutes( TimeOnly time ) => time.Hour * 60 + time.Minute;
}
