using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Courts;

/// <summary>One site's courts on one day: its open hours and what the public sees of each booking (RTC-04).</summary>
public sealed class CourtDay
{
	public const int SlotMinutes = BookingSegment.SlotMinutes;

	public required DateOnly Date { get; init; }

	public required SiteHours.Day Hours { get; init; }

	/// <summary>The active courts' numbers, in order.</summary>
	public required IReadOnlyList<int> Courts { get; init; }

	/// <summary>One row per court booked, cut to the day's open hours.</summary>
	public required IReadOnlyList<PublicBookingView> Bookings { get; init; }

	/// <param name="except">A booking being edited, whose courts count as free; null for none.</param>
	public static async Task<CourtDay> LoadAsync( RtcDbContext db, Site site, DateOnly date, int? except = null )
	{
		var hours = ( await SiteHours.LoadAsync( db, date, date ) ).For( site.Id, date );

		var courts = await db.Courts.AsNoTracking()
			.Where( c => c.SiteId == site.Id && c.Active )
			.OrderBy( c => c.Number )
			.Select( c => c.Number )
			.ToListAsync();

		var bookings = await PublicBookingView.ListAsync( db, site.Id, date );

		return new CourtDay
		{
			Date = date,
			Hours = hours,
			Courts = courts,
			Bookings = [ .. bookings.Where( b => courts.Contains( b.Court ) && b.BookingId != except ).SelectMany( b => Cut( b, hours.Ranges ) ) ]
		};
	}

	/// <param name="minutes">A whole number of <see cref="SlotMinutes"/>.</param>
	/// <returns>How many groups could play <paramref name="minutes"/> from <paramref name="start"/>: each court free the whole time counts one, then each chain of courts that can still be built on what's left (RTC-04).</returns>
	public static int Capacity( CourtDay day, TimeOnly start, int minutes )
	{
		var slots = minutes / SlotMinutes;
		var first = start.Hour * 60 + start.Minute;

		var free = day.Courts
			.Select( court => Enumerable.Range( 0, slots ).Select( i => day.IsFree( court, first + i * SlotMinutes ) ).ToArray() )
			.ToList();

		var count = 0;

		foreach ( var court in free.Where( f => f.All( open => open ) ).ToList() )
		{
			Array.Fill( court, false );
			count++;
		}

		while ( Chain( free ) is { } chain )
		{
			for ( var i = 0; i < chain.Length; i++ )
			{
				free[ chain[ i ] ][ i ] = false;
			}

			count++;
		}

		return count;
	}

	/// <param name="minute">The slot's start, in minutes after midnight.</param>
	/// <returns>The court is inside open hours and not booked for that half hour.</returns>
	public bool IsFree( int court, int minute )
	{
		var end = minute + SlotMinutes;

		return Hours.Ranges.Any( r => Minutes( r.Opens ) <= minute && end <= Minutes( r.Closes ) )
			&& !Bookings.Any( b => b.Court == court && Minutes( b.Start ) < end && Minutes( b.End ) > minute );
	}

	/// <returns>For each slot, the index in <paramref name="free"/> of the court to play on, along the chain with the fewest court changes; null when no chain covers every slot.</returns>
	private static int[]? Chain( List<bool[]> free )
	{
		const int unreachable = int.MaxValue / 2;

		var courts = free.Count;
		var slots = courts == 0 ? 0 : free[ 0 ].Length;
		if ( slots == 0 ) return null;

		var changes = free.Select( f => f[ 0 ] ? 0 : unreachable ).ToArray();
		var cameFrom = new int[ slots, courts ];

		for ( var i = 1; i < slots; i++ )
		{
			var fewest = changes.Min();
			var fewestCourt = Array.IndexOf( changes, fewest );
			var next = new int[ courts ];

			for ( var c = 0; c < courts; c++ )
			{
				if ( !free[ c ][ i ] )
				{
					next[ c ] = unreachable;
				}
				else if ( changes[ c ] <= fewest + 1 )
				{
					next[ c ] = changes[ c ];
					cameFrom[ i, c ] = c;
				}
				else
				{
					next[ c ] = fewest + 1;
					cameFrom[ i, c ] = fewestCourt;
				}
			}

			changes = next;
		}

		var last = Array.IndexOf( changes, changes.Min() );
		if ( changes[ last ] >= unreachable ) return null;

		var path = new int[ slots ];
		path[ slots - 1 ] = last;

		for ( var i = slots - 1; i > 0; i-- )
		{
			path[ i - 1 ] = cameFrom[ i, path[ i ] ];
		}

		return path;
	}

	private static IEnumerable<PublicBookingView> Cut( PublicBookingView booking, IReadOnlyList<SiteHours.Range> ranges ) => ranges
		.Where( r => booking.Start < r.Closes && booking.End > r.Opens )
		.Select( r => booking with { Start = booking.Start > r.Opens ? booking.Start : r.Opens, End = booking.End < r.Closes ? booking.End : r.Closes } );

	private static int Minutes( TimeOnly time ) => time.Hour * 60 + time.Minute;
}
