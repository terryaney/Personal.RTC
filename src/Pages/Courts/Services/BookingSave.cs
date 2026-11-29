using System.Globalization;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Courts;

/// <summary>Saves a booking of any type from the booking dialog: RTC-04's save checks, the conflict and ball machine checks with the insert in one transaction, then what Booking Saved shows.</summary>
public static class BookingSave
{
	/// <param name="MemberId">Null for a guest typed in the dialog, saved from <paramref name="Name"/>.</param>
	/// <param name="Custom">The hourly price typed for a Custom rate, e.g. "15" or "$15.50".</param>
	/// <param name="PaidBy">"Cash", "Credit" or null.</param>
	public sealed record PlayerInput( int? MemberId, string? Name, int RateId, string? Custom, bool GuestFeeWaived, string? PaidBy );

	/// <param name="Start">Minutes after midnight; each segment runs to the next one's start, the last to the booking's end.</param>
	public sealed record SegmentInput( int Start, IReadOnlyList<int> Courts );

	/// <param name="Start">Minutes after midnight.</param>
	/// <param name="Type">A <see cref="BookingType"/> name; null is a Reservation.</param>
	/// <param name="GroupName">Permanent Court Time's public name; blank saves as "PCT".</param>
	/// <param name="ProgramName">Class / Program's program, picked or typed.</param>
	/// <param name="Instructor">Private Lesson's instructor; blank for none.</param>
	/// <param name="Reason">Closed's public reason; required for Closed.</param>
	/// <param name="Confirmed">Staff answered Save's confirm, so players already booked and guests to add or with the fee waived are accepted.</param>
	public sealed record Input( string Date, int Start, int End, string? Type, IReadOnlyList<SegmentInput> Segments, IReadOnlyList<PlayerInput> Players, bool BallMachine, string? GroupName, string? ProgramName, string? Instructor, string? Reason, string? Notes, bool Confirmed );

	public const int TextLimit = 100;

	/// <param name="Field">What the dialog focuses: "start", "courts", "players", "custom:{player index}", "group", "program", "instructor" or "reason"; null for none.</param>
	public sealed record Problem( string Message, string? Field );

	/// <param name="Name">"Quinlan, Pat".</param>
	public sealed record CheckGuest( string Name, bool ToAdd, bool FeeWaived );

	/// <param name="Booked">"Pat Quinlan is already booked 4pm–5pm on Court 3. Book them here too?"</param>
	public sealed record Check( IReadOnlyList<string> Booked, IReadOnlyList<CheckGuest> Guests );

	public sealed record Fact( string Label, IReadOnlyList<string> Lines );

	/// <param name="Lead">The sentence staff read to the caller.</param>
	/// <param name="Moves">"At 4:00pm, use Court 4" per stretch when the booking changes courts; empty otherwise.</param>
	public sealed record Saved( string Lead, IReadOnlyList<string> Moves, IReadOnlyList<Fact> Facts );

	/// <summary>Exactly one is set: why it can't save, what staff must confirm first, or what was saved.</summary>
	public sealed record Result( Problem? Problem, Check? Check, Saved? Saved );

	private sealed record Stretch( int Start, int End, IReadOnlyList<int> Courts );

	private sealed record Line( Member? Member, string Name, CourtRate Rate, int Cents, bool Guest, bool FeeWaived, PaymentMethod? Paid );

	/// <param name="staff">The signed-in staff member's email, for <see cref="Booking.CreatedBy"/>.</param>
	/// <param name="now">Club time.</param>
	/// <param name="anyStart">The sign-in may book a start already past today (Admin for now; RTC-04).</param>
	public static async Task<Result> SaveAsync( RtcDbContext db, Site site, Input input, string staff, DateTime now, bool anyStart )
	{
		if ( !DateOnly.TryParseExact( input.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date ) ) return Fail( "Choose a day for the booking.", null );
		if ( date < DateOnly.FromDateTime( now ) ) return Fail( "A booking can't be made on a day that's already past.", null );
		if ( date == DateOnly.FromDateTime( now ) && !anyStart && input.Start < BookingDialog.CurrentSlot( now ) ) return Fail( "That start time has already passed. Only an Admin can book an earlier start today.", "start" );

		if ( !Enum.TryParse<BookingType>( input.Type ?? nameof( BookingType.Reservation ), out var type ) || !Enum.IsDefined( type ) ) return Fail( "Choose a type for the booking.", null );

		var day = await CourtDay.LoadAsync( db, site, date );
		if ( Shape( input, day ) is { } shape ) return new Result( shape, null, null );

		var details = Details( type, input );
		if ( details.Problem is not null ) return new Result( details.Problem, null, null );

		var stretches = Stretches( input );
		var lines = new List<Line>();
		var players = TakesPlayers( type ) ? input.Players : [];
		var ballMachine = type == BookingType.Reservation && input.BallMachine;

		var rates = await db.CourtRates
			.Where( r => r.SiteId == site.Id && !r.IsDeleted && r.Kind != CourtRateKind.Pct )
			.ToDictionaryAsync( r => r.Id );

		var ids = players.Where( p => p.MemberId is not null ).Select( p => p.MemberId!.Value ).Distinct().ToList();
		var members = await db.Members.Where( m => ids.Contains( m.Id ) && m.Active ).ToDictionaryAsync( m => m.Id );

		if ( type == BookingType.Reservation && players.Count == 0 ) return Fail( "Add at least one player to save a reservation.", "players" );

		for ( var k = 0; k < players.Count; k++ )
		{
			var player = players[ k ];
			Member? member = null;
			string name;

			if ( player.MemberId is { } id )
			{
				if ( !members.TryGetValue( id, out member ) ) return Fail( "A player picked is no longer on the member list. Pick them again.", "players" );

				name = $"{member.FirstName} {member.LastName}";
			}
			else
			{
				name = TitleCase( player.Name );
				if ( !name.Contains( ' ' ) ) return Fail( $"Type a first and a last name for the guest '{name}'.", "players" );
			}

			if ( lines.Any( l => member is not null ? l.Member == member : l.Member is null && string.Equals( l.Name, name, StringComparison.OrdinalIgnoreCase ) ) ) continue;
			if ( !rates.TryGetValue( player.RateId, out var rate ) ) return Fail( $"Choose a rate for {name}.", "players" );
			if ( !BookingDialog.IsOffered( rate, date ) ) return Fail( $"{rate.Name} isn't offered on {Long( date )}. Choose another rate for {name}.", "players" );

			var cents = rate.HourlyCents ?? 0;

			if ( rate.Kind == CourtRateKind.Custom )
			{
				if ( Price( player.Custom ) is not { } custom ) return Fail( $"Type an hourly price for {name}'s Custom rate, e.g. 15 or $15.50.", $"custom:{k}" );

				cents = custom;
			}

			var guest = member?.IsGuest ?? true;
			PaymentMethod? paid = player.PaidBy switch
			{
				nameof( PaymentMethod.Cash ) => PaymentMethod.Cash,
				nameof( PaymentMethod.Credit ) => PaymentMethod.Credit,
				_ => null
			};

			lines.Add( new Line( member, name, rate, cents, guest, guest && player.GuestFeeWaived, paid ) );
		}

		if ( !input.Confirmed )
		{
			var booked = await BookedAsync( db, site, date, input, lines );
			var guests = lines
				.Where( l => l.Member is null || l.FeeWaived )
				.Select( l => new CheckGuest( LastFirst( l.Name ), l.Member is null, l.FeeWaived ) )
				.ToList();

			if ( booked.Count > 0 || guests.Count > 0 ) return new Result( null, new Check( booked, guests ), null );
		}

		await using var transaction = await db.Database.BeginTransactionAsync();

		if ( await ClashAsync( db, site, date, stretches ) is { } clash ) return Fail( clash, "courts" );
		if ( ballMachine && await MachineProblemAsync( db, site, date, input ) is { } machines ) return Fail( machines, null );

		var courts = await db.Courts.Where( c => c.SiteId == site.Id && c.Active ).ToDictionaryAsync( c => c.Number );

		var booking = new Booking
		{
			SiteId = site.Id,
			Date = date,
			Start = Time( input.Start ),
			End = Time( input.End ),
			Type = type,
			GroupName = details.GroupName,
			ProgramName = details.ProgramName,
			Instructor = details.Instructor,
			Reason = details.Reason,
			BallMachine = ballMachine,
			Notes = string.IsNullOrWhiteSpace( input.Notes ) ? null : input.Notes.Trim(),
			CreatedBy = staff,
			CreatedAt = now
		};

		foreach ( var stretch in stretches )
		{
			foreach ( var number in stretch.Courts )
			{
				var segment = new BookingSegment { Booking = booking, Court = courts[ number ], Start = Time( stretch.Start ), End = Time( stretch.End ) };
				segment.FillSlots( date );
				booking.Segments.Add( segment );
			}
		}

		var added = new List<string>();

		foreach ( var line in lines )
		{
			var member = line.Member ?? await GuestAsync( db, line.Name, added );

			booking.Players.Add( new BookingPlayer
			{
				Member = member,
				Name = line.Name,
				IsMember = !line.Guest,
				GuestFeeWaived = line.FeeWaived,
				PaidBy = line.Paid,
				CourtRate = line.Rate,
				RateCents = line.Cents,
				Sort = booking.Players.Count + 1
			} );
		}

		db.Bookings.Add( booking );

		try
		{
			await db.SaveChangesAsync();
			await transaction.CommitAsync();
		}
		catch ( DbUpdateException )
		{
			return Fail( "Someone else just booked one of these courts. Court Availability above shows what's free now.", "courts" );
		}

		return new Result( null, null, Done( date, input, type, details, ballMachine, stretches, lines, added ) );
	}

	/// <summary>A type's own fields, trimmed, with blanks as null; Group Name defaults to "PCT".</summary>
	private sealed record Detail( Problem? Problem, string? GroupName = null, string? ProgramName = null, string? Instructor = null, string? Reason = null );

	/// <returns>Reservation and Private Lesson take players; the other types don't (RTC-04).</returns>
	private static bool TakesPlayers( BookingType type ) => type is BookingType.Reservation or BookingType.PrivateLesson;

	private static Detail Details( BookingType type, Input input )
	{
		(string? Value, string? Field, string? Label) text = type switch
		{
			BookingType.Pct => ( input.GroupName, "group", "Group Name" ),
			BookingType.Program => ( input.ProgramName, "program", "Class or Program" ),
			BookingType.PrivateLesson => ( input.Instructor, "instructor", "Instructor" ),
			BookingType.Closed => ( input.Reason, "reason", "Reason" ),
			_ => ( null, null, null )
		};

		var value = string.IsNullOrWhiteSpace( text.Value ) ? null : text.Value.Trim();
		if ( value?.Length > TextLimit ) return new Detail( new Problem( $"Keep the {text.Label} to {TextLimit} characters or fewer.", text.Field ) );

		return type switch
		{
			BookingType.Pct => new Detail( null, GroupName: value ?? "PCT" ),
			BookingType.Program when value is null => new Detail( new Problem( "Choose a class or program, or type its name.", "program" ) ),
			BookingType.Program => new Detail( null, ProgramName: value ),
			BookingType.PrivateLesson => new Detail( null, Instructor: value ),
			BookingType.Closed when value is null => new Detail( new Problem( "Type why the court is closed, e.g. Net repair.", "reason" ) ),
			BookingType.Closed => new Detail( null, Reason: value ),
			_ => new Detail( null )
		};
	}

	/// <returns>Why the times or courts can't be booked as sent, before anything is read but the day; null when they can.</returns>
	private static Problem? Shape( Input input, CourtDay day )
	{
		const int slot = CourtDay.SlotMinutes;

		if ( input.Start < 0 || input.End > 24 * 60 || input.End <= input.Start || input.Start % slot != 0 || input.End % slot != 0 ) return new Problem( "Choose a start time for the booking.", "start" );

		var range = Range( input.Start, input.End );

		for ( var minute = input.Start; minute < input.End; minute += slot )
		{
			if ( !day.Hours.Ranges.Any( r => Minutes( r.Opens ) <= minute && minute + slot <= Minutes( r.Closes ) ) ) return new Problem( $"No reservation possible {range}: the courts aren't open then. Try another start time or length.", "start" );
		}

		var segments = input.Segments;
		if ( segments.Count == 0 || segments[ 0 ].Start != input.Start ) return new Problem( $"The courts chosen don't cover {range}. Choose courts again.", "courts" );

		for ( var k = 0; k < segments.Count; k++ )
		{
			var start = segments[ k ].Start;
			var end = k + 1 < segments.Count ? segments[ k + 1 ].Start : input.End;

			if ( start % slot != 0 || end <= start || end > input.End ) return new Problem( $"The courts chosen don't cover {range}. Choose courts again.", "courts" );
			if ( segments[ k ].Courts.Count == 0 ) return new Problem( $"Choose a court for {Range( start, end )}.", "courts" );
			if ( segments.Count > 1 && segments[ k ].Courts.Distinct().Count() > 1 ) return new Problem( $"Several courts at once must be free the whole time: choose one court for {Range( start, end )}.", "courts" );
			if ( segments[ k ].Courts.FirstOrDefault( c => !day.Courts.Contains( c ) ) is var missing and > 0 ) return new Problem( $"Court {missing} can't be booked. Choose courts again.", "courts" );
		}

		return null;
	}

	private static List<Stretch> Stretches( Input input ) => [ .. input.Segments.Select( ( s, k ) => new Stretch(
		s.Start,
		k + 1 < input.Segments.Count ? input.Segments[ k + 1 ].Start : input.End,
		[ .. s.Courts.Distinct().Order() ]
	) ) ];

	/// <returns>Each picked player on another booking that overlaps, at either site: never a block, only a question (RTC-04).</returns>
	private static async Task<IReadOnlyList<string>> BookedAsync( RtcDbContext db, Site site, DateOnly date, Input input, List<Line> lines )
	{
		var ids = lines.Where( l => l.Member is not null ).Select( l => l.Member!.Id ).ToList();
		if ( ids.Count == 0 ) return [];

		var start = Time( input.Start );
		var end = Time( input.End );

		var rows = await db.BookingPlayers.AsNoTracking()
			.Where( p => ids.Contains( p.MemberId ) && p.Booking.Date == date && p.Booking.CancelledAt == null && !p.Booking.MovedInside && p.Booking.Start < end && p.Booking.End > start )
			.Select( p => new { p.MemberId, p.Booking.Start, p.Booking.End, p.Booking.SiteId, Site = p.Booking.Site.Name, Courts = p.Booking.Segments.Select( s => s.Court.Number ).ToList() } )
			.ToListAsync();

		return [ .. lines
			.Where( l => l.Member is not null )
			.SelectMany( l => rows.Where( r => r.MemberId == l.Member!.Id ).Take( 1 ).Select( r =>
				$"{l.Name} is already booked {Range( Minutes( r.Start ), Minutes( r.End ) )} on {( r.SiteId == site.Id ? "" : $"the {r.Site} " )}{CourtsSay( [ .. r.Courts.Distinct().Order() ] )}. Book them here too?" ) ) ];
	}

	/// <returns>The first chosen court another booking holds, naming that booking; null when every court is free.</returns>
	private static async Task<string?> ClashAsync( RtcDbContext db, Site site, DateOnly date, List<Stretch> stretches )
	{
		var items = await StaffBookings.ListAsync( db, site.Id, date );

		foreach ( var stretch in stretches )
		{
			foreach ( var court in stretch.Courts )
			{
				var hit = items.FirstOrDefault( i => i.Court == court && Minutes( i.Start ) < stretch.End && Minutes( i.End ) > stretch.Start );
				if ( hit is null ) continue;

				return $"Court {court} is already booked {Range( Minutes( hit.Start ), Minutes( hit.End ) )}: {hit.Title}{( hit.Who is null ? "" : $" ({hit.Who})" )}. Court Availability above shows what's free.";
			}
		}

		return null;
	}

	/// <returns>Why a ball machine can't be added: none this season, or every one already booked at some time the booking covers; null when one is free.</returns>
	private static async Task<string?> MachineProblemAsync( RtcDbContext db, Site site, DateOnly date, Input input )
	{
		var allowed = await BookingDialog.MachineCountAsync( db, site.Id, date );
		if ( allowed == 0 ) return $"The {site.Name} has no ball machine this season. Turn Ball Machine off to save.";

		var machines = await BookingDialog.MachinesAsync( db, site.Id, date, null );

		for ( var minute = input.Start; minute < input.End; minute += CourtDay.SlotMinutes )
		{
			var busy = machines.Where( m => m.Start <= minute && minute < m.End ).ToList();
			if ( busy.Count < allowed ) continue;

			var which = allowed == 1 ? "The ball machine is" : allowed == 2 ? "Both ball machines are" : $"All {allowed} ball machines are";

			return $"{which} booked {Range( busy.Max( m => m.Start ), busy.Min( m => m.End ) )} on {CourtsSay( [ .. busy.SelectMany( m => m.Courts ).Distinct().Order() ] )}.";
		}

		return null;
	}

	/// <returns>The active guest already listed with this name, else a new guest row (RTC-04: typed guests join the member list when the booking saves).</returns>
	private static async Task<Member> GuestAsync( RtcDbContext db, string name, List<string> added )
	{
		var space = name.LastIndexOf( ' ' );
		var first = name[ ..space ];
		var last = name[ ( space + 1 ).. ];

		var existing = await db.Members.FirstOrDefaultAsync( m => m.IsGuest && m.Active && m.FirstName.ToLower() == first.ToLower() && m.LastName.ToLower() == last.ToLower() );
		if ( existing is not null ) return existing;

		var guest = new Member { FirstName = first, LastName = last, IsGuest = true, Active = true };
		db.Members.Add( guest );
		added.Add( LastFirst( name ) );

		return guest;
	}

	/// <returns>"Reservation", "Permanent Court Time", "Class / Program", "Private Lesson", "Closed".</returns>
	public static string TypeName( BookingType type ) => type switch
	{
		BookingType.Pct => "Permanent Court Time",
		BookingType.Program => "Class / Program",
		BookingType.PrivateLesson => "Private Lesson",
		BookingType.Closed => "Closed",
		_ => "Reservation"
	};

	private static Saved Done( DateOnly date, Input input, BookingType type, Detail details, bool ballMachine, List<Stretch> stretches, List<Line> lines, List<string> added )
	{
		var when = $"{Long( date )}, from {Clock( input.Start )} to {Clock( input.End )}";
		var first = stretches[ 0 ];
		var verb = type == BookingType.Closed ? "closed" : "booked";

		var lead = stretches.Count == 1
			? $"{CourtsSay( first.Courts )} {( first.Courts.Count == 1 ? "is" : "are" )} {verb} {when}."
			: $"{char.ToUpperInvariant( verb[ 0 ] )}{verb[ 1.. ]} {when}, changing courts:";

		var facts = new List<Fact> { new( "Type", [ TypeName( type ) ] ) };

		switch ( type )
		{
			case BookingType.Pct: facts.Add( new Fact( "Group Name", [ details.GroupName! ] ) ); break;
			case BookingType.Program: facts.Add( new Fact( "Program", [ details.ProgramName! ] ) ); break;
			case BookingType.PrivateLesson: facts.Add( new Fact( "Instructor", [ details.Instructor ?? "None" ] ) ); break;
			case BookingType.Closed when details.Reason is not null: facts.Add( new Fact( "Reason", [ details.Reason ] ) ); break;
		}

		if ( lines.Count > 0 ) facts.Add( new Fact( lines.Count == 1 ? "Player" : "Players", [ .. lines.Select( RateLine ) ] ) );
		if ( added.Count > 0 ) facts.Add( new Fact( "Guests Added", [ $"{string.Join( "; ", added )} (found by name next time)" ] ) );
		if ( type == BookingType.Reservation ) facts.Add( new Fact( "Ball Machine", [ ballMachine ? "Yes" : "No" ] ) );

		if ( !string.IsNullOrWhiteSpace( input.Notes ) ) facts.Add( new Fact( "Desk Notes", [ input.Notes.Trim() ] ) );

		return new Saved(
			lead,
			stretches.Count == 1 ? [] : [ .. stretches.Select( s => $"At {Clock( s.Start )}, use {CourtsSay( s.Courts )}" ) ],
			facts
		);

		static string RateLine( Line l )
		{
			var custom = l.Rate.Kind == CourtRateKind.Custom ? $", {Money( l.Cents )} per hour" : "";
			var fee = !l.Guest ? "" : l.FeeWaived ? ", Guest Fee waived" : ", with Guest Fee";
			var paid = l.Paid is { } method ? $", paid {method}" : ", not paid";

			return $"{l.Name}{( l.Guest ? " (guest)" : "" )}: {l.Rate.Name}{custom}{fee}{paid}";
		}
	}

	/// <returns>"$15.50", "15.5" or "15" in cents; null for anything else, or zero.</returns>
	public static int? Price( string? text )
	{
		var cleaned = ( text ?? "" ).Replace( "$", "" ).Replace( ",", "" ).Trim();

		return decimal.TryParse( cleaned, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var dollars ) && dollars > 0 && dollars < 10000
			? (int)Math.Round( dollars * 100 )
			: null;
	}

	/// <returns>"pat  quinlan" → "Pat Quinlan".</returns>
	public static string TitleCase( string? name ) => string.Join( ' ', ( name ?? "" )
		.Split( (char[]?)null, StringSplitOptions.RemoveEmptyEntries )
		.Select( w => char.ToUpperInvariant( w[ 0 ] ) + w[ 1.. ].ToLowerInvariant() ) );

	/// <returns>"Pat Quinlan" → "Quinlan, Pat".</returns>
	private static string LastFirst( string name )
	{
		var space = name.LastIndexOf( ' ' );

		return space < 0 ? name : $"{name[ ( space + 1 ).. ]}, {name[ ..space ]}";
	}

	/// <returns>"Court 4", "Courts 5 and 6", "Courts 1, 2 and 3".</returns>
	private static string CourtsSay( IReadOnlyList<int> courts ) => courts.Count == 1
		? $"Court {courts[ 0 ]}"
		: $"Courts {string.Join( ", ", courts.Take( courts.Count - 1 ) )} and {courts[ ^1 ]}";

	private static string Money( int cents ) => ( cents / 100m ).ToString( cents % 100 == 0 ? "$0" : "$0.00", CultureInfo.InvariantCulture );

	private static string Long( DateOnly date ) => date.ToString( "dddd, MMMM d", CultureInfo.InvariantCulture );

	/// <returns>"4:00pm".</returns>
	private static string Clock( int minutes ) => SiteHours.Clock( Time( minutes ) );

	/// <returns>"4pm–5:30pm".</returns>
	private static string Range( int from, int to ) => OpenTimes.Range( from, to );

	private static TimeOnly Time( int minutes ) => new( minutes / 60 % 24, minutes % 60 );

	private static int Minutes( TimeOnly time ) => time.Hour * 60 + time.Minute;

	private static Result Fail( string message, string? field ) => new( new Problem( message, field ), null, null );
}
