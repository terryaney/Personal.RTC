using System.Globalization;

namespace Rtc.Web.Pages.Courts;

/// <summary>The Full Schedule: courts as columns, half hours as rows, each booking a block over its courts (RTC-04). Staff see every name; the public's render is built but not linked (Terry, 2026-11-28).</summary>
public static class CourtSchedule
{
	/// <summary>Courts on screen at once on a phone, paged with ‹ › (RTC-04); Scripts/rtc/court-pager.ts has the same number.</summary>
	public const int PhoneCourts = 2;

	/// <summary>One court's stretch of a booking, worded for whoever is looking.</summary>
	/// <param name="Who">The players, instructor or notes under the title; null with none.</param>
	/// <param name="Repeats">Part of a weekly series.</param>
	public sealed record Item( int BookingId, BookingType Type, int Court, TimeOnly Start, TimeOnly End, string Title, string? Who, bool Repeats );

	/// <param name="Column">The first court's grid column, counting the time column as 1.</param>
	/// <param name="ColumnEnd">The grid line after the last court.</param>
	/// <param name="Row">The first half hour's grid row, counting the header as 1.</param>
	/// <param name="Kind">"member", "pct", "class", "private" or "closed", for the block's colour.</param>
	/// <param name="Times">"4pm–5:30pm", with " · Courts 1, 2" when it covers more than one.</param>
	/// <param name="Booking">Staff only: the booking a click opens; null for the public.</param>
	/// <param name="Say">Staff only: the whole booking for the delete confirm, "Reservation, Court 4, 4pm–5pm".</param>
	public sealed record Block( int Column, int ColumnEnd, int Row, int RowEnd, string Kind, string Title, string? Who, string Times, bool Repeats, int? Booking, string? Say );

	/// <param name="Rows">One label per half hour: "8:00am" on the hour, empty on the half.</param>
	/// <param name="Now">Half hours from the first row to now, e.g. "15.33"; null when now isn't on the schedule.</param>
	/// <param name="Opens">The first row's start, minutes after midnight; each cell carries its own start for the booking dialog.</param>
	/// <param name="Deletes">Staff who may delete on this day: each block gets its trash can.</param>
	public sealed record View( IReadOnlyList<int> Courts, IReadOnlyList<string> Rows, IReadOnlyList<Block> Blocks, string? Now, string NowLabel, int Opens, bool Deletes );

	/// <returns>The public's items: the label, an instructor as "with {name}", a Closed court's reason, and the names the public may see.</returns>
	public static IReadOnlyList<Item> Public( CourtDay day ) => [ .. day.Bookings.Select( b => new Item(
		b.BookingId,
		b.Type,
		b.Court,
		b.Start,
		b.End,
		b.Label,
		Join( b.Instructor is null ? null : $"with {b.Instructor}", b.Reason, b.Names.Count == 0 ? null : string.Join( ", ", b.Names ) ),
		false
	) ) ];

	/// <param name="now">The time of day when <paramref name="day"/> is today; null otherwise.</param>
	/// <param name="staff">Blocks carry their booking, so a click opens it.</param>
	/// <param name="deletes">Blocks get a trash can.</param>
	/// <returns>Null when the site is closed that day.</returns>
	public static View? For( CourtDay day, IReadOnlyList<Item> items, TimeOnly? now, bool staff = false, bool deletes = false )
	{
		if ( !day.Hours.IsOpen ) return null;

		var opens = day.Hours.Ranges.Min( r => Minutes( r.Opens ) );
		var closes = day.Hours.Ranges.Max( r => Minutes( r.Closes ) );
		var slots = ( closes - opens ) / CourtDay.SlotMinutes;

		var rows = Enumerable.Range( 0, slots )
			.Select( i => opens + i * CourtDay.SlotMinutes )
			.Select( m => m % 60 == 0 ? Clock( m ) : "" )
			.ToList();

		var blocks = new List<Block>();
		var column = day.Courts.Select( ( court, i ) => ( court, i ) ).ToDictionary( x => x.court, x => x.i );
		var says = staff ? items.GroupBy( i => i.BookingId ).ToDictionary( g => g.Key, g => Say( g.ToList() ) ) : new Dictionary<int, string>();

		foreach ( var booking in items.GroupBy( b => ( b.BookingId, b.Start, b.End ) ) )
		{
			var first = booking.First();
			var columns = booking.Where( b => column.ContainsKey( b.Court ) ).Select( b => column[ b.Court ] ).Distinct().Order().ToList();
			var from = Math.Max( Minutes( first.Start ), opens );
			var to = Math.Min( Minutes( first.End ), closes );
			if ( columns.Count == 0 || to <= from ) continue;

			var row = ( from - opens ) / CourtDay.SlotMinutes + 2;
			var rowEnd = ( to - opens + CourtDay.SlotMinutes - 1 ) / CourtDay.SlotMinutes + 2;
			var courts = columns.Count > 1 ? $" · Courts {string.Join( ", ", columns.Select( i => day.Courts[ i ] ) )}" : "";
			var times = $"{OpenTimes.Range( Minutes( first.Start ), Minutes( first.End ) )}{courts}";

			for ( var k = 0; k < columns.Count; )
			{
				var run = k;
				while ( run + 1 < columns.Count && columns[ run + 1 ] == columns[ run ] + 1 ) run++;

				blocks.Add( new Block( columns[ k ] + 2, columns[ run ] + 3, row, rowEnd, Kind( first.Type ), first.Title, first.Who, times, first.Repeats,
					staff ? first.BookingId : null, staff ? says[ first.BookingId ] : null ) );
				k = run + 1;
			}
		}

		var nowMinute = now is { } time ? Minutes( time ) : -1;
		var showNow = nowMinute >= opens && nowMinute < closes;

		return new View(
			day.Courts,
			rows,
			blocks,
			showNow ? ( ( nowMinute - opens ) / (double)CourtDay.SlotMinutes ).ToString( "0.##", CultureInfo.InvariantCulture ) : null,
			showNow ? Availability.Short( nowMinute ) : "",
			opens,
			staff && deletes
		);
	}

	/// <returns>"Reservation, Court 4, 4pm–5pm": the title, the courts the booking starts on and its whole time.</returns>
	private static string Say( List<Item> parts )
	{
		var start = parts.Min( p => p.Start );
		var end = parts.Max( p => p.End );
		var courts = parts.Where( p => p.Start == start ).Select( p => p.Court ).Distinct().Order().ToList();

		return $"{parts[ 0 ].Title}, {( courts.Count == 1 ? $"Court {courts[ 0 ]}" : $"Courts {string.Join( ", ", courts )}" )}, {OpenTimes.Range( Minutes( start ), Minutes( end ) )}";
	}

	/// <returns>The parts that aren't null or empty, joined by " · "; null with none.</returns>
	public static string? Join( params string?[] parts )
	{
		var text = string.Join( " · ", parts.Where( p => !string.IsNullOrEmpty( p ) ) );

		return text == "" ? null : text;
	}

	private static string Kind( BookingType type ) => type switch
	{
		BookingType.Reservation => "member",
		BookingType.Pct => "pct",
		BookingType.Program => "class",
		BookingType.PrivateLesson => "private",
		_ => "closed"
	};

	/// <returns>"8:00am".</returns>
	private static string Clock( int minutes ) => new TimeOnly( minutes / 60, minutes % 60 ).ToString( "h:mmtt", CultureInfo.InvariantCulture ).ToLowerInvariant();

	private static int Minutes( TimeOnly time ) => time.Hour * 60 + time.Minute;
}
