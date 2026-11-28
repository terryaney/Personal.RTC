using System.Globalization;

namespace Rtc.Web.Pages.Courts;

/// <summary>The Full Schedule: courts as columns, half hours as rows, each booking a block over its courts (RTC-04). The public's render is built but not linked (Terry, 2026-11-28).</summary>
public static class CourtSchedule
{
	/// <param name="Column">The first court's grid column, counting the time column as 1.</param>
	/// <param name="ColumnEnd">The grid line after the last court.</param>
	/// <param name="Row">The first half hour's grid row, counting the header as 1.</param>
	/// <param name="Kind">"member", "pct", "class", "private" or "closed", for the block's colour.</param>
	/// <param name="Who">The instructor and the names the public may see; null with none.</param>
	/// <param name="Times">"4pm–5:30pm", with " · Courts 1, 2" when it covers more than one.</param>
	public sealed record Block( int Column, int ColumnEnd, int Row, int RowEnd, string Kind, string Title, string? Who, string Times );

	/// <param name="Rows">One label per half hour: "8:00am" on the hour, empty on the half.</param>
	/// <param name="Now">Half hours from the first row to now, e.g. "15.33"; null when now isn't on the schedule.</param>
	public sealed record View( IReadOnlyList<int> Courts, IReadOnlyList<string> Rows, IReadOnlyList<Block> Blocks, string? Now, string NowLabel );

	/// <param name="now">The time of day when <paramref name="day"/> is today; null otherwise.</param>
	/// <returns>Null when the site is closed that day.</returns>
	public static View? For( CourtDay day, TimeOnly? now )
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

		foreach ( var booking in day.Bookings.GroupBy( b => ( b.BookingId, b.Start, b.End ) ) )
		{
			var first = booking.First();
			var columns = booking.Where( b => column.ContainsKey( b.Court ) ).Select( b => column[ b.Court ] ).Order().ToList();
			if ( columns.Count == 0 ) continue;
			var row = ( Minutes( first.Start ) - opens ) / CourtDay.SlotMinutes + 2;
			var rowEnd = ( Minutes( first.End ) - opens ) / CourtDay.SlotMinutes + 2;
			var who = string.Join( " · ", new[] { first.Instructor is null ? null : $"with {first.Instructor}", first.Names.Count == 0 ? null : string.Join( ", ", first.Names ) }.Where( s => s is not null ) );
			var courts = columns.Count > 1 ? $" · Courts {string.Join( ", ", columns.Select( i => day.Courts[ i ] ) )}" : "";
			var times = $"{OpenTimes.Range( Minutes( first.Start ), Minutes( first.End ) )}{courts}";

			for ( var k = 0; k < columns.Count; )
			{
				var run = k;
				while ( run + 1 < columns.Count && columns[ run + 1 ] == columns[ run ] + 1 ) run++;

				blocks.Add( new Block( columns[ k ] + 2, columns[ run ] + 3, row, rowEnd, Kind( first.Type ), first.Label, who == "" ? null : who, times ) );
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
			showNow ? Availability.Short( nowMinute ) : ""
		);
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
