using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Courts;

namespace Rtc.Web.Pages.Admin.Seasons;

/// <summary>Bookings left outside a site's open hours by a closure or changed hours; they aren't cancelled, so the desk calls whoever needs telling.</summary>
public static class OutsideHours
{
	/// <param name="Booking">"Reservation, Court 2, 4pm-5pm".</param>
	/// <param name="Tell">Who to tell, as <see cref="BookingClose.Tell"/> words it.</param>
	public sealed record Row( DateOnly Date, int BookingId, string Booking, IReadOnlyList<string> Tell, BookingType Type )
	{
		public Group Group => GroupOf( Type );
	}

	/// <summary>How the desk handles them: member bookings are charged by the booking, PCT and programs are paid ahead.</summary>
	public enum Group { Members, Pct, Programs }

	/// <summary>Each group's table heading, its handler key and what its bookings are called in a confirm.</summary>
	public static readonly IReadOnlyList<(Group Group, string Heading, string Key, string Noun)> Groups =
	[
		( Group.Members, "Member Bookings", "members", "member bookings" ),
		( Group.Pct, "PCT Groups", "pct", "PCT bookings" ),
		( Group.Programs, "Programs / Events", "programs", "program and event bookings" )
	];

	public static Group GroupOf( BookingType type ) => type switch
	{
		BookingType.Pct => Group.Pct,
		BookingType.Program => Group.Programs,
		_ => Group.Members
	};

	/// <returns>"6 member bookings, 4 PCT bookings and 6 program bookings", leaving out groups with none.</returns>
	public static string Counts( IEnumerable<Row> rows )
	{
		var parts = Groups
			.Select( g => ( g.Group, Count: rows.Count( r => r.Group == g.Group ) ) )
			.Where( g => g.Count > 0 )
			.Select( g => $"{g.Count} {g.Group switch { Group.Pct => "PCT", Group.Programs => "program", _ => "member" }} {( g.Count == 1 ? "booking" : "bookings" )}" )
			.ToList();

		return parts.Count <= 1 ? string.Concat( parts ) : $"{string.Join( ", ", parts.Take( parts.Count - 1 ) )} and {parts[ ^1 ]}";
	}

	/// <param name="key">An <see cref="Groups"/> key ("members", "pct", "programs").</param>
	/// <returns>The rows in that group; every row for null or an unknown key.</returns>
	public static IReadOnlyList<Row> InGroup( IEnumerable<Row> rows, string? key )
	{
		var only = Groups.Where( g => g.Key == key ).Select( g => (Group?)g.Group ).FirstOrDefault();
		return [ .. rows.Where( r => only is null || r.Group == only ) ];
	}

	/// <summary>Deletes each booking, one date each, as the Full Schedule's trash can would, with an audit row naming the closure.</summary>
	/// <param name="from">The season's or exception's name.</param>
	/// <returns>A message for the page, and the problems when some couldn't be cancelled.</returns>
	public static async Task<(string Message, string? Problem)> CancelAsync( RtcDbContext db, Site site, IReadOnlyList<Row> rows, string staff, string account, DateTime now, bool anyStart, string from )
	{
		var problems = 0;

		foreach ( var row in rows )
		{
			if ( ( await BookingSave.DeleteAsync( db, site, row.BookingId, BookingRepeat.Scope.One, staff, now, anyStart, account, from, byClosure: true ) ).Problem is not null ) problems++;
		}

		var cancelled = rows.Count - problems;

		return (
			$"Cancelled {cancelled} {( cancelled == 1 ? "booking" : "bookings" )} in {from}.",
			problems == 0 ? null : $"{problems} couldn't be cancelled; they're still listed."
		);
	}

	/// <returns>The bookings outside a season's weekly hours, from <paramref name="today"/> on, leaving out days an exception covers (listed there).</returns>
	public static async Task<IReadOnlyList<Row>> ForSeasonAsync( RtcDbContext db, SiteSeason season, IReadOnlyList<SiteException> exceptions, DateOnly today )
	{
		var first = season.FirstDate > today ? season.FirstDate : today;
		if ( season.LastDate < first ) return [];

		var rows = await ListAsync( db, season.SiteId, first, season.LastDate );
		var mine = exceptions.Where( e => e.SiteId == season.SiteId ).ToList();

		return [ .. rows.Where( r => !mine.Any( e => e.FirstDate <= r.Date && r.Date <= e.LastDate ) ) ];
	}

	/// <returns>The bookings left outside open hours on any of <paramref name="exceptions"/>' days, from <paramref name="today"/> on.</returns>
	public static async Task<IReadOnlyList<Row>> ForExceptionsAsync( RtcDbContext db, int siteId, IReadOnlyList<SiteException> exceptions, DateOnly today )
	{
		var mine = exceptions.Where( e => e.SiteId == siteId && e.LastDate >= today ).ToList();
		if ( mine.Count == 0 ) return [];

		var rows = await ListAsync( db, siteId, today, mine.Max( e => e.LastDate ) );

		return [ .. rows.Where( r => mine.Any( e => e.FirstDate <= r.Date && r.Date <= e.LastDate ) ) ];
	}

	/// <returns>From <paramref name="first"/> to <paramref name="last"/>, by date then start.</returns>
	public static async Task<IReadOnlyList<Row>> ListAsync( RtcDbContext db, int siteId, DateOnly first, DateOnly last )
	{
		var segments = await db.BookingSegments.AsNoTracking()
			.Where( s => s.Booking.SiteId == siteId && s.Booking.Date >= first && s.Booking.Date <= last
				&& !s.Booking.MovedInside && s.Booking.Type != BookingType.Closed )
			.Select( s => new { s.BookingId, s.Booking.Date, s.Start, s.End } )
			.ToListAsync();

		if ( segments.Count == 0 ) return [];

		var hours = await SiteHours.LoadAsync( db, first, last );
		var days = new Dictionary<DateOnly, SiteHours.Day>();
		SiteHours.Day Day( DateOnly date ) => days.TryGetValue( date, out var day ) ? day : days[ date ] = hours.For( siteId, date );

		var ids = segments
			.Where( s => !Day( s.Date ).Covers( s.Start, s.End ) )
			.Select( s => s.BookingId )
			.Distinct()
			.ToList();

		if ( ids.Count == 0 ) return [];

		var bookings = await BookingParts.WithParts( db ).AsNoTracking()
			.Where( b => ids.Contains( b.Id ) )
			.OrderBy( b => b.Date ).ThenBy( b => b.Start )
			.ToListAsync();

		return [ .. bookings.Select( b => new Row( b.Date, b.Id, BookingSave.Say( b ), BookingClose.Tell( b ), b.Type ) ) ];
	}
}
