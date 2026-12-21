using System.Globalization;

namespace Rtc.Web.Pages.Courts;

/// <summary>The Full Schedule: courts as columns, half hours as rows, each booking a block over its courts (RTC-04). Staff see every name; the public sees labels, and a signed-in member their own name too.</summary>
public static class CourtSchedule
{
	internal static async Task<View?> PreviewAsync( RtcDbContext db, Site site, CourtDay day, int? except = null ) =>
		For( day, await StaffBookings.ListAsync( db, site.Id, day.Date, except ), null );

	/// <summary>Courts on screen at once on a phone, paged with ‹ › (RTC-04); Scripts/rtc/court-pager.ts has the same number.</summary>
	public const int PhoneCourts = 2;

	/// <summary>One court's stretch of a booking, worded for whoever is looking.</summary>
	/// <param name="Who">The players, instructor or notes under the title; null with none.</param>
	/// <param name="Repeats">Part of a series.</param>
	/// <param name="DropIn">A class of a program that records drop-in names.</param>
	/// <param name="Mine">A signed-in member's own upcoming reservation: its chip opens it and drags.</param>
	/// <param name="Attend">A drop-in class a signed-in member can join ("join"), leave ("leave"), or can't join while full ("full"); null otherwise.</param>
	/// <param name="AttendCounts">Leaving now adds to the member's drop-in cancel count.</param>
	/// <param name="Menu">A signed-in member's chip menu on a reservation: "own" (Open Booking and Cancel Booking), "shared" (Cancel Booking) or "group" (Remove Me From Booking and Cancel Booking); null for none.</param>
	/// <param name="CancelCounts">Cancelling now adds to the member's reservation cancel count.</param>
	public sealed record Item( int BookingId, BookingType Type, int Court, TimeOnly Start, TimeOnly End, string Title, string? Who, bool Repeats, bool DropIn = false, bool Mine = false, string? Attend = null, bool AttendCounts = false, string? Menu = null, bool CancelCounts = false, bool BallMachine = false );

	/// <param name="Column">The first court's grid column, counting the time column as 1.</param>
	/// <param name="ColumnEnd">The grid line after the last court.</param>
	/// <param name="Row">The first half hour's grid row, counting the header as 1.</param>
	/// <param name="Kind">"member", "pct", "class", "private" or "closed", for the block's colour.</param>
	/// <param name="Times">"4pm-5:30pm", with " · Courts 1, 2" when it covers more than one.</param>
	/// <param name="Booking">The booking whose menu a click opens, for staff or a member with a <see cref="Item.Menu"/>; null for the public.</param>
	/// <param name="Say">With <paramref name="Booking"/>: the whole booking for the cancel confirm, "Reservation, Court 4, 4pm-5pm".</param>
	/// <param name="Names">Staff who may record who showed up on this day, and it's a drop-in class: its chip shows the people icon (RTC-18 decision 22).</param>
	/// <param name="Ended">The booking is already over: drawn lighter, and for staff its pencil opens the billing-only edit with no series choice.</param>
	/// <param name="Drags">Staff who may change it, and it's a single booking (not a series date) in one solid block on side-by-side courts, so it can be dragged (RTC-04).</param>
	/// <param name="CutTop">A Closed block covers the booking's start, so the block starts below it.</param>
	/// <param name="CutBottom">A Closed block covers the booking's end, so the block ends above it.</param>
	/// <param name="Covered">A Closed block covers the whole booking, so it's drawn on top.</param>
	/// <param name="Shade">Only a Closed block's hatching; its label is a separate block on the courts no covered booking sits on.</param>
	/// <param name="Part">A Closed label narrower than its hatching.</param>
	/// <param name="Attend">See <see cref="Item.Attend"/>; <paramref name="AttendId"/> is the class's booking.</param>
	/// <param name="Call">A drop-in class on the public schedule: its chip links to <see cref="View.Call"/>.</param>
	/// <param name="Join">A court that holds part of a booking beside a taller block of it: "l" or "r" for the side it joins, drawn as one shape with no text; null otherwise.</param>
	public sealed record Block( int Column, int ColumnEnd, int Row, int RowEnd, string Kind, string Title, string? Who, string Times, bool Repeats, int? Booking, string? Say, bool Drags, bool SiteClosure = false, int? ExceptionId = null, bool Names = false, bool Ended = false,
		bool CutTop = false, bool CutBottom = false, bool Covered = false, bool Shade = false, bool Part = false, string? Attend = null, int? AttendId = null, bool AttendCounts = false, string? Menu = null, bool CancelCounts = false, bool BallMachine = false, bool Call = false,
		string? Join = null );

	/// <param name="Rows">One label per half hour: "8:00am" on the hour, empty on the half.</param>
	/// <param name="Now">Half hours from the first row to now, e.g. "15.33"; null when now isn't on the schedule.</param>
	/// <param name="Opens">The first row's start, minutes after midnight; each cell carries its own start for the booking dialog.</param>
	/// <param name="Deletes">Staff who may edit on this day: the solid blocks can be dragged.</param>
	/// <param name="Earliest">The earliest start a drag may land on, minutes after midnight (the current half hour, for staff who can't book earlier today); null for any.</param>
	/// <param name="Call">The site's <c>tel:</c> link for public drop-in chips; null when no one may see it.</param>
	public sealed record View( IReadOnlyList<int> Courts, IReadOnlyList<string> Rows, IReadOnlyList<Block> Blocks, string? Now, string NowLabel, int Opens, bool Deletes, int? Earliest = null, string? Call = null );

	/// <returns>The public's items: the label, an instructor as "with {name}", a Closed court's reason, and the names the public may see.</returns>
	public static IReadOnlyList<Item> Public( CourtDay day ) => [ .. day.Bookings.Select( b => new Item(
		b.BookingId,
		b.Type,
		b.Court,
		b.Start,
		b.End,
		b.Label,
		Join( b.Display, b.Instructor is null ? null : $"with {b.Instructor}", b.Reason, b.Spots ),
		false,
		b.DropIn,
		BallMachine: b.BallMachine
	) ) ];

	/// <param name="now">The time of day when <paramref name="day"/> is today; null otherwise.</param>
	/// <param name="staff">Blocks carry their booking, so a click opens it.</param>
	/// <param name="deletes">The solid blocks can be dragged.</param>
	/// <param name="earliest">See <see cref="View.Earliest"/>.</param>
	/// <param name="names">Drop-in class chips carry the Record Who Showed Up icon.</param>
	/// <param name="today">The club's date; with it, a booking that's over is marked <see cref="Block.Ended"/>.</param>
	/// <param name="member">A signed-in member is looking: their <see cref="Item.Mine"/> bookings open and drag, no earlier than <paramref name="earliest"/>.</param>
	/// <returns>Null when the site has no hours that day (closed for the season). A day an exception closes keeps its usual rows, under a Closed block.</returns>
	/// <param name="call">See <see cref="View.Call"/>.</param>
	public static View? For( CourtDay day, IReadOnlyList<Item> items, TimeOnly? now, bool staff = false, bool deletes = false, int? earliest = null, bool names = false, DateOnly? today = null, bool member = false, string? call = null )
	{
		var span = day.Hours.Span;
		if ( span.Count == 0 ) return null;

		var opens = span.Min( r => Minutes( r.Opens ) );
		var closes = span.Max( r => Minutes( r.Closes ) );
		var slots = ( closes - opens ) / CourtDay.SlotMinutes;

		var rows = Enumerable.Range( 0, slots )
			.Select( i => opens + i * CourtDay.SlotMinutes )
			.Select( m => m % 60 == 0 ? Clock( m ) : "" )
			.ToList();

		var blocks = new List<Block>();
		var column = day.Courts.Select( ( court, i ) => ( court, i ) ).ToDictionary( x => x.court, x => x.i );
		var editable = staff ? items : items.Where( i => i.Menu is not null );
		var says = editable.GroupBy( i => i.BookingId ).ToDictionary( g => g.Key, g => Say( g.ToList() ) );
		var drags = ( staff && deletes ? items : items.Where( i => i.Mine ) )
			.GroupBy( i => i.BookingId ).Where( g => !g.First().Repeats && Solid( g.ToList() ) ).Select( g => g.Key ).ToHashSet();

		bool Solid( List<Item> parts )
		{
			if ( parts.Any( p => p.Start != parts[ 0 ].Start || p.End != parts[ 0 ].End ) ) return false;
			if ( Minutes( parts[ 0 ].Start ) < opens || Minutes( parts[ 0 ].End ) > closes ) return false;

			var at = parts.Select( p => column.GetValueOrDefault( p.Court, -1 ) ).Distinct().Order().ToList();

			return at[ 0 ] >= 0 && at[ ^1 ] - at[ 0 ] == at.Count - 1;
		}

		var shut = Shut( day, opens, closes ).ToList();
		var owners = new List<int>();

		foreach ( var booking in items.GroupBy( b => ( b.BookingId, b.Start, b.End ) ) )
		{
			var first = booking.First();
			var columns = booking.Where( b => column.ContainsKey( b.Court ) ).Select( b => column[ b.Court ] ).Distinct().Order().ToList();
			var from = Math.Max( Minutes( first.Start ), opens );
			var to = Math.Min( Minutes( first.End ), closes );
			if ( columns.Count == 0 || to <= from ) continue;

			var row = ( from - opens ) / CourtDay.SlotMinutes + 2;
			var rowEnd = ( to - opens + CourtDay.SlotMinutes - 1 ) / CourtDay.SlotMinutes + 2;
			var (cutTop, cutBottom, covered) = ( false, false, false );

			foreach ( var closed in shut )
			{
				if ( row >= closed.Row && rowEnd <= closed.RowEnd ) covered = true;
				else if ( row >= closed.Row && row < closed.RowEnd ) ( row, cutTop ) = ( closed.RowEnd, true );
				else if ( rowEnd > closed.Row && rowEnd <= closed.RowEnd ) ( rowEnd, cutBottom ) = ( closed.Row, true );
			}

			var courts = columns.Count > 1 ? $" · Courts {string.Join( ", ", columns.Select( i => day.Courts[ i ] ) )}" : "";
			var times = $"{OpenTimes.Range( Minutes( first.Start ), Minutes( first.End ) )}{courts}";

			for ( var k = 0; k < columns.Count; )
			{
				var run = k;
				while ( run + 1 < columns.Count && columns[ run + 1 ] == columns[ run ] + 1 ) run++;

				blocks.Add( new Block( columns[ k ] + 2, columns[ run ] + 3, row, rowEnd, Kind( first.Type ), first.Title, first.Who, times, first.Repeats,
					says.ContainsKey( first.BookingId ) ? first.BookingId : null, says.GetValueOrDefault( first.BookingId ), drags.Contains( first.BookingId ) && !cutTop && !cutBottom, Names: staff && names && first.DropIn,
						Ended: today is { } t && ( day.Date < t || day.Date == t && now is { } at && booking.Max( b => b.End ) <= at ),
						CutTop: cutTop, CutBottom: cutBottom, Covered: covered, Attend: first.Attend, AttendId: first.Attend is null ? null : first.BookingId, AttendCounts: first.AttendCounts, Menu: first.Menu, CancelCounts: first.CancelCounts, BallMachine: first.BallMachine, Call: call is not null && first.DropIn ) );
				owners.Add( first.BookingId );
				k = run + 1;
			}
		}

		foreach ( var group in Enumerable.Range( 0, owners.Count ).GroupBy( k => owners[ k ] ).Where( g => g.Skip( 1 ).Any() ).Select( g => g.ToList() ) )
		{
			foreach ( var k in group )
			{
				var piece = blocks[ k ];
				var main = group.Where( j => j != k ).Select( j => blocks[ j ] ).FirstOrDefault( b =>
					( b.ColumnEnd == piece.Column || b.Column == piece.ColumnEnd ) && b.Row <= piece.Row && b.RowEnd >= piece.RowEnd && b.RowEnd - b.Row > piece.RowEnd - piece.Row );
				if ( main is not null ) blocks[ k ] = piece with { Join = main.ColumnEnd == piece.Column ? "l" : "r" };
			}
		}

		foreach ( var closed in shut )
		{
			var taken = blocks.Where( b => b.Covered && b.Row < closed.RowEnd && b.RowEnd > closed.Row )
				.SelectMany( b => Enumerable.Range( b.Column, b.ColumnEnd - b.Column ) )
				.ToHashSet();
			var first = Enumerable.Range( closed.Column, closed.ColumnEnd - closed.Column ).FirstOrDefault( c => !taken.Contains( c ) );

			if ( taken.Count == 0 || first == 0 )
			{
				blocks.Add( closed );
				continue;
			}

			var last = first;
			while ( last + 1 < closed.ColumnEnd && !taken.Contains( last + 1 ) ) last++;

			blocks.Add( closed with { Shade = true } );
			blocks.Add( closed with { Column = first, ColumnEnd = last + 1, Part = true } );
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
			staff && deletes,
			staff && deletes || member ? earliest : null,
			call
		);
	}

	/// <returns>One Closed block across every court per stretch of usual hours that an exception closed.</returns>
	private static IEnumerable<Block> Shut( CourtDay day, int opens, int closes )
	{
		bool In( IEnumerable<SiteHours.Range> ranges, int slot ) => ranges.Any( r => Minutes( r.Opens ) <= slot && slot + CourtDay.SlotMinutes <= Minutes( r.Closes ) );
		var usual = day.Hours.Usual ?? [];
		int? from = null;

		for ( var slot = opens; slot <= closes; slot += CourtDay.SlotMinutes )
		{
			var shut = slot < closes && In( usual, slot ) && !In( day.Hours.Ranges, slot );

			if ( shut )
			{
				from ??= slot;
				continue;
			}

			if ( from is not { } start ) continue;

			var causes = day.Hours.Exceptions.Where( e => e.Kind == SiteExceptionKind.Closed
				&& ( e.Opens is null || e.Closes is null || Minutes( e.Opens.Value ) < slot && Minutes( e.Closes.Value ) > start ) ).ToList();
			if ( causes.Count == 0 && day.Hours.Exceptions.LastOrDefault( e => e.Kind == SiteExceptionKind.Special ) is { } special ) causes.Add( special );
			yield return new Block(
				2, day.Courts.Count + 2,
				( start - opens ) / CourtDay.SlotMinutes + 2, ( slot - opens ) / CourtDay.SlotMinutes + 2,
				"closed", "Closed", string.Join( "; ", causes.Select( e => e.Reason ).Where( r => !string.IsNullOrWhiteSpace( r ) ).Distinct() ),
				OpenTimes.Range( start, slot ), false, null, null, false, true, causes.Count == 1 ? causes[ 0 ].Id : null
			);
			from = null;
		}
	}

	/// <returns>"Reservation, Court 4, 4pm-5pm": the title, the courts the booking starts on and its whole time.</returns>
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

	/// <returns>"member", "pct", "class", "private" or "closed", a booking type's colour class.</returns>
	public static string Kind( BookingType type ) => type switch
	{
		BookingType.Reservation => "member",
		BookingType.Pct => "pct",
		BookingType.Program => "class",
		BookingType.PrivateLesson => "private",
		BookingType.BirthdayParty => "party",
		_ => "closed"
	};

	/// <returns>"8:00am".</returns>
	private static string Clock( int minutes ) => new TimeOnly( minutes / 60, minutes % 60 ).ToString( "h:mmtt", CultureInfo.InvariantCulture ).ToLowerInvariant();

	private static int Minutes( TimeOnly time ) => time.Hour * 60 + time.Minute;
}
