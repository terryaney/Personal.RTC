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
	/// <param name="GroupId">Permanent Court Time's <see cref="PctGroup"/>; null is No Group.</param>
	/// <param name="ProgramName">Class / Program's program, picked or typed.</param>
	/// <param name="Instructor">Private Lesson's instructor; blank for none.</param>
	/// <param name="Reason">Closed's public reason; required for Closed.</param>
	/// <param name="Confirmed">Staff answered Save's confirm, so players already booked and guests to add or with the fee waived are accepted.</param>
	/// <param name="BookingId">The booking Edit Booking changes; null for a new one. Its date stays the booking's.</param>
	/// <param name="RepeatUntil">"yyyy-MM-dd": a new booking repeats weekly through this date, or a series changed from this date on runs to it; null for neither.</param>
	/// <param name="Scope">Editing a series date: "one" or "following".</param>
	/// <param name="Conflicts">"leave" or "cancel": what happens to later dates that can't take a change to all that follow.</param>
	/// <param name="ProgramId">Class / Program's picked program; null for an event or a typed name.</param>
	/// <param name="ScheduleKey">The picked program's schedule, when it has several.</param>
	/// <param name="LevelKey">The picked program's level; null for the program alone.</param>
	/// <param name="EventId">Class / Program's picked club event.</param>
	/// <param name="CourtDisplay">Class / Program's public line under its name; blank for none.</param>
	/// <param name="Replaces">Book Again: the booking to cancel once this new one saves; null otherwise.</param>
	/// <param name="SpecialKey">The picked program's special day; null for a regular class.</param>
	public sealed record Input( string Date, int Start, int End, string? Type, IReadOnlyList<SegmentInput> Segments, IReadOnlyList<PlayerInput> Players, bool BallMachine, int? GroupId, string? ProgramName, string? Instructor, string? Reason, string? Notes, bool Confirmed, int? BookingId = null, string? RepeatUntil = null, string? Scope = null, string? Conflicts = null, int? ProgramId = null, string? ScheduleKey = null, string? LevelKey = null, int? EventId = null, string? CourtDisplay = null, int? Replaces = null, string? MachinePayment = null, string? SpecialKey = null );

	/// <param name="BookingId">The booking to delete.</param>
	/// <param name="Scope">A series date: "one" or "following".</param>
	public sealed record DeleteInput( int BookingId, string? Scope = null );

	public sealed record AttendanceInput( int BookingId, IReadOnlyList<PlayerInput> Players, bool Confirmed );

	/// <param name="Problem">Why it wasn't deleted; null once it is.</param>
	/// <param name="Message">"Deleted: Reservation, Court 4, 4pm-5pm, Sunday, November 29."</param>
	public sealed record Deleted( string? Problem, string? Message );

	public const int TextLimit = 100;

	/// <param name="Field">What the dialog focuses: "start", "courts", "players", "custom:{player index}", "group", "program", "instructor" or "reason"; null for none.</param>
	public sealed record Problem( string Message, string? Field );

	/// <param name="Name">"Quinlan, Pat".</param>
	public sealed record CheckGuest( string Name, bool ToAdd, bool FeeWaived );

	/// <param name="Booked">"Pat Quinlan is already booked 4pm-5pm on Court 3. Book them here too?"</param>
	/// <param name="Closing">A Closed booking's cancelled and shortened bookings and who to tell; null otherwise.</param>
	/// <param name="Skipped">The new dates a series can't take, "Wednesday, December 23: closed"; left out when it saves.</param>
	/// <param name="Conflicts">Later dates that can't take a change to all that follow; staff choose to leave or cancel them.</param>
	/// <param name="Cancelled">"Dec 22, Dec 29": the dates a shorter Until cancels.</param>
	public sealed record Check( IReadOnlyList<string> Booked, IReadOnlyList<CheckGuest> Guests, BookingClose.Closing? Closing = null, IReadOnlyList<string>? Skipped = null, IReadOnlyList<string>? Conflicts = null, string? Cancelled = null );

	public sealed record Fact( string Label, IReadOnlyList<string> Lines );

	/// <param name="Lead">The sentence staff read to the caller.</param>
	/// <param name="Moves">"At 4:00pm, use Court 4" per stretch when the booking changes courts; empty otherwise.</param>
	/// <param name="Following">How many later series dates changed with this one.</param>
	public sealed record Saved( string Lead, IReadOnlyList<string> Moves, IReadOnlyList<Fact> Facts, int Following = 0 );

	/// <summary>Exactly one is set: why it can't save, what staff must confirm first, or what was saved.</summary>
	public sealed record Result( Problem? Problem, Check? Check, Saved? Saved );

	/// <param name="Start">Minutes after midnight.</param>
	public sealed record Stretch( int Start, int End, IReadOnlyList<int> Courts );

	private sealed record Line( Member? Member, string Name, CourtRate? Rate, int Cents, bool Guest, bool FeeWaived, PaymentMethod? Paid );

	/// <param name="staff">The signed-in staff member's email, for <see cref="Booking.CreatedBy"/>.</param>
	/// <param name="now">Club time.</param>
	/// <param name="anyStart">The sign-in may book a start already past today (Admin for now; RTC-04).</param>
	/// <param name="email">Emails the Reservation players a Closed booking cancels or shortens.</param>
	public static async Task<Result> SaveAsync( RtcDbContext db, IEmailSender email, Site site, Input input, string staff, DateTime now, bool anyStart )
	{
		Booking? existing = null;
		DateOnly date;

		if ( input.BookingId is { } bookingId )
		{
			existing = await BookingHistory.WithParts( db ).SingleOrDefaultAsync( b => b.Id == bookingId && b.SiteId == site.Id && b.CancelledAt == null );
			if ( existing is null ) return Fail( "This booking was deleted meanwhile. Close the dialog to see the schedule now.", null );

			date = existing.Date;
			if ( !BookingDialog.CanChange( date, now, anyStart ) ) return Fail( "Only an Admin can change a booking on a day that's already past.", null );
			if ( existing.SeriesId is not null && input.Scope?.ToLowerInvariant() is not ( "one" or "following" ) )
				return Fail( "Choose which bookings in the series to change.", "scope" );
		}
		else
		{
			if ( !DateOnly.TryParseExact( input.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date ) ) return Fail( "Choose a day for the booking.", null );
			if ( date < DateOnly.FromDateTime( now ) ) return Fail( "A booking can't be made on a day that's already past.", null );
		}

		var keptStart = existing is not null && input.Start == Minutes( existing.Start );
		if ( date == DateOnly.FromDateTime( now ) && !anyStart && !keptStart && input.Start < BookingDialog.CurrentSlot( now ) ) return Fail( "That start time has already passed. Only an Admin can book an earlier start today.", "start" );

		if ( !Enum.TryParse<BookingType>( input.Type ?? nameof( BookingType.Reservation ), out var type ) || !Enum.IsDefined( type ) ) return Fail( "Choose a type for the booking.", null );

		var day = await CourtDay.LoadAsync( db, site, date );
		if ( Shape( input, day ) is { } shape ) return new Result( shape, null, null );
		if ( type == BookingType.Closed && input.Segments.Count > 1 ) return Fail( $"A court is closed the whole time, with no moves: choose courts for {Range( input.Start, input.End )} again.", "courts" );

		var details = Details( type, input );
		if ( type == BookingType.Program ) details = await LinkAsync( db, site, details, existing );
		if ( details.Problem is not null ) return new Result( details.Problem, null, null );

		if ( type == BookingType.Pct && input.GroupId is { } groupId )
		{
			// A group deleted since the booking was made stays on it until staff pick another.
			var kept = existing?.PctGroupId;
			var group = await db.PctGroups.SingleOrDefaultAsync( g => g.Id == groupId && g.SiteId == site.Id && ( !g.IsDeleted || g.Id == kept ) );
			if ( group is null ) return Fail( "That PCT group was deleted meanwhile. Choose another group, or No Group.", "group" );

			details = details with { Group = group };
		}

		var scope = existing?.SeriesId is null ? BookingRepeat.Scope.One : BookingRepeat.ParseScope( input.Scope );
		var replacedId = existing is null ? input.Replaces : null;
		var except = existing?.Id ?? replacedId;
		var following = scope == BookingRepeat.Scope.Following;
		if ( following && !BookingRepeat.Repeats( type ) ) return Fail( $"A {TypeName( type )} doesn't repeat. Choose Change Just This One to make this date a {TypeName( type )}.", "scope" );

		// A new series' Until, or a changed Until for this date and all that follow.
		DateOnly? until = null;

		if ( ( existing is null || following ) && !string.IsNullOrWhiteSpace( input.RepeatUntil ) )
		{
			if ( existing is null && !BookingRepeat.Repeats( type ) ) return Fail( $"A {TypeName( type )} doesn't repeat. Choose Does Not Repeat.", "repeat" );

			var parsed = DateOnly.TryParseExact( input.RepeatUntil, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var last );
			if ( !parsed || last < date || ( existing is null && last == date ) ) return Fail( $"Choose an Until date after {Long( date )}.", "until" );

			var max = await BookingRepeat.MaxUntilAsync( db, site.Id, date );
			if ( last > max ) return Fail( $"A series can't run past the season's last date. Choose an Until date by {max.ToString( "MMMM d, yyyy", CultureInfo.InvariantCulture )}.", "until" );

			until = last;
		}

		var conflictChoice = input.Conflicts?.ToLowerInvariant() switch
		{
			"leave" => BookingRepeat.Conflicts.Leave,
			"cancel" => BookingRepeat.Conflicts.Cancel,
			_ => (BookingRepeat.Conflicts?)null
		};

		var stretches = Stretches( input );
		var lines = new List<Line>();
		var players = TakesPlayers( type ) ? input.Players : [];
		var ballMachine = type == BookingType.Reservation && input.BallMachine;
		if ( input.MachinePayment is not (null or "Unpaid" or "Cash" or "Credit") ) return Fail( "Choose Cash, Credit or Unpaid for the ball machine.", null );
		var had = existing?.Players.GroupBy( p => p.MemberId ).ToDictionary( g => g.Key, g => g.First() ) ?? [];
		var hadRates = had.Values.Select( p => p.CourtRateId ).ToList();
		var lessonPrices = type == BookingType.PrivateLesson ? await LessonPrices.LoadAsync( db ) : null;

		var rates = await db.CourtRates
			.Where( r => r.SiteId == site.Id && ( !r.IsDeleted || hadRates.Contains( r.Id ) ) && r.Kind != CourtRateKind.Pct )
			.ToDictionaryAsync( r => r.Id );

		var ids = players.Where( p => p.MemberId is not null ).Select( p => p.MemberId!.Value ).Distinct().ToList();
		var members = await db.Members.Include( m => m.Memberships ).Where( m => ids.Contains( m.Id ) && m.MergedIntoMemberId == null ).ToDictionaryAsync( m => m.Id );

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
			var guest = member is null || !member.Memberships.Any( m => m.SiteId == site.Id );
			PaymentMethod? paid = player.PaidBy switch
			{
				nameof( PaymentMethod.Cash ) => PaymentMethod.Cash,
				nameof( PaymentMethod.Credit ) => PaymentMethod.Credit,
				_ => null
			};

			// A player kept on their rate keeps the price they were booked at, and a rate since deleted or no longer offered stays allowed for them.
			var before = member is null ? null : had.GetValueOrDefault( member.Id );
			if ( lessonPrices is not null )
			{
				var minutes = input.End - input.Start;
				var keep = existing?.Type == BookingType.PrivateLesson && before is { CourtRateId: null }
					&& before.IsMember == !guest && ( existing.End - existing.Start ).TotalMinutes == minutes;
				var price = keep ? before!.RateCents : lessonPrices.Amount( !guest, minutes );
				if ( price is null ) return Fail( $"Set the {( guest ? "public" : "member" )} Private Lessons price before booking {name}.", "players" );
				lines.Add( new Line( member, name, null, price.Value, guest, false, paid ) );
				continue;
			}
			if ( !rates.TryGetValue( player.RateId, out var rate ) ) return Fail( $"Choose a rate for {name}.", "players" );
			var keptRate = before?.CourtRateId == rate.Id;

			if ( !keptRate && ( rate.IsDeleted || !BookingDialog.IsOffered( rate, date ) ) ) return Fail( $"{rate.Name} isn't offered on {Long( date )}. Choose another rate for {name}.", "players" );

			var cents = keptRate ? before!.RateCents : rate.HourlyCents ?? 0;

			if ( rate.Kind == CourtRateKind.Custom )
			{
				if ( Price( player.Custom ) is not { } custom ) return Fail( $"Type an hourly price for {name}'s Custom rate, e.g. 15 or $15.50.", $"custom:{k}" );

				cents = custom;
			}

			lines.Add( new Line( member, name, rate, cents, guest, guest && player.GuestFeeWaived, paid ) );
		}

		var closedCourts = type == BookingType.Closed ? stretches[ 0 ].Courts : [];

		// Changing this and all that follow: the series this date is in, its later dates not changed on their own, and the dates a shorter Until cancels.
		var rule = following ? await db.BookingSeries.SingleAsync( s => s.Id == existing!.SeriesId ) : null;
		List<Booking> follow = following
			? await BookingHistory.WithParts( db ).Where( b => b.SeriesId == existing!.SeriesId && b.Id != existing.Id && b.Date > date && b.CancelledAt == null && !b.IsException ).OrderBy( b => b.Date ).ToListAsync()
			: [];
		List<Booking> cut = rule is not null && until is { } end && end < rule.LastDate
			? await BookingHistory.WithParts( db ).Where( b => b.SeriesId == rule.Id && b.Date > end && b.CancelledAt == null ).OrderBy( b => b.Date ).ToListAsync()
			: [];
		follow = [ .. follow.Where( b => !cut.Contains( b ) ) ];
		if ( follow.Append( existing ).Any( b => b is { Type: BookingType.Program, Players.Count: > 0 } && ( type != BookingType.Program || b.SiteProgramId != details.ProgramId ) ) )
		{
			return Fail( "Remove the recorded attendance on each affected date before changing its program or booking type.", "program" );
		}
		if ( type == BookingType.Program && input.Players.Count > 0 && details.DropIn is null )
		{
			return Fail( "This program does not record drop-in names. Reopen the booking before saving.", "program" );
		}

		// A new series' dates, or the weeks a longer Until adds after the series' last date.
		List<DateOnly> later = until is not { } through ? []
			: rule is null ? BookingRepeat.Later( date, through )
			: [ .. BookingRepeat.Later( date, through ).Where( d => d > rule.LastDate ) ];

		var rewritten = follow.Select( b => b.Id ).ToList();
		if ( existing is not null ) rewritten.Add( existing.Id );

		var conflicts = await BookingRepeat.SkipsAsync( db, site, [ .. follow.Select( b => b.Date ) ], input.Start, input.End, stretches, rewritten );

		if ( !input.Confirmed || ( conflicts.Count > 0 && conflictChoice is null ) )
		{
			var closing = type == BookingType.Closed ? await BookingClose.FindAsync( db, site.Id, date, input.Start, input.End, closedCourts, except ) : [];
			var skipped = await BookingRepeat.SkipsAsync( db, site, later, input.Start, input.End, stretches, [] );

			List<(DateOnly Date, int? Id)> dates =
			[
				( date, except ),
				.. later.Where( d => skipped.All( s => s.Date != d ) ).Select( d => ( d, (int?)null ) ),
				.. follow.Where( b => conflicts.All( c => c.Date != b.Date ) ).Select( b => ( b.Date, (int?)b.Id ) )
			];

			var booked = new List<string>();
			foreach ( var (when, id) in dates ) booked.AddRange( await BookedAsync( db, site, when, input, lines, id, dates.Count > 1 ) );

			var guests = lines
				.Select( l => ( Line: l, NewlyWaived: l.FeeWaived && !( l.Member is not null && had.TryGetValue( l.Member.Id, out var was ) && was.GuestFeeWaived ) ) )
				.Where( x => x.Line.Member is null || x.NewlyWaived )
				.Select( x => new CheckGuest( LastFirst( x.Line.Name ), x.Line.Member is null, x.NewlyWaived ) )
				.ToList();

			if ( booked.Count > 0 || guests.Count > 0 || closing.Count > 0 || skipped.Count > 0 || conflicts.Count > 0 || cut.Count > 0 )
			{
				return new Result( null, new Check(
					booked,
					guests,
					closing.Count > 0 ? BookingClose.Describe( closing ) : null,
					skipped.Count > 0 ? [ .. skipped.Select( BookingRepeat.Line ) ] : null,
					conflicts.Count > 0 ? [ .. conflicts.Select( BookingRepeat.Line ) ] : null,
					cut.Count > 0 ? BookingRepeat.Dates( cut.Select( b => b.Date ) ) : null
				), null );
			}
		}

		await using var transaction = await db.Database.BeginTransactionAsync();
		Booking? original = null;
		if ( replacedId is { } originalId )
		{
			original = await BookingHistory.WithParts( db ).SingleOrDefaultAsync( b => b.Id == originalId && b.SiteId == site.Id && b.CancelledAt == null );
			if ( original is null || !BookingDialog.CanChange( original.Date, now, anyStart ) )
				return Fail( "The original booking can no longer be rescheduled.", null );
		}

		var effects = type == BookingType.Closed ? await BookingClose.FindAsync( db, site.Id, date, input.Start, input.End, closedCourts, except ) : [];

		if ( type != BookingType.Closed && await ClashAsync( db, site, date, stretches, except ) is { } clash ) return Fail( clash, "courts" );
		if ( ballMachine && await MachineProblemAsync( db, site, date, input, except ) is { } machines ) return Fail( machines, null );

		conflicts = await BookingRepeat.SkipsAsync( db, site, [ .. follow.Select( b => b.Date ) ], input.Start, input.End, stretches, rewritten );
		if ( conflicts.Count > 0 && conflictChoice is null ) return Fail( "Some later dates can't take this change now. Save again to choose what happens to them.", "courts" );

		var clashing = follow.Where( b => conflicts.Any( c => c.Date == b.Date ) ).ToList();
		follow = [ .. follow.Except( clashing ) ];

		var skips = await BookingRepeat.SkipsAsync( db, site, later, input.Start, input.End, stretches, [] );
		var courts = await db.Courts.Where( c => c.SiteId == site.Id && c.Active ).ToDictionaryAsync( c => c.Number );
		List<Booking> rows = existing is null ? [] : [ existing, .. follow ];
		List<Booking> cancelled = [ .. cut, .. conflictChoice == BookingRepeat.Conflicts.Cancel ? clashing : [] ];
		if ( original is not null ) cancelled.Add( original );
		var befores = rows.ToDictionary( b => b, BookingHistory.Snapshot );
		var booking = existing ?? new Booking { SiteId = site.Id, Date = date, CreatedBy = staff, CreatedAt = now };
		var created = later.Where( d => skips.All( s => s.Date != d ) ).Select( d => new Booking { SiteId = site.Id, Date = d, CreatedBy = staff, CreatedAt = now } ).ToList();
		var added = new List<string>();
		var guestRows = new Dictionary<string, Member>( StringComparer.OrdinalIgnoreCase );

		if ( details.DropIn is { } dropIn )
		{
			if ( booking.Type != BookingType.Program )
			{
				db.BookingPlayers.RemoveRange( booking.Players );
				booking.Players.Clear();
			}
			if ( await ApplyAttendanceAsync( db, booking, dropIn, input.Players, added, input.Confirmed, appendOnly: false ) is { } issue ) return issue;
		}

		try
		{
			if ( effects.Count > 0 ) await BookingClose.ApplyAsync( db, effects, staff, now );

			foreach ( var row in cancelled ) CancelRow( db, row, staff, now );
			if ( conflictChoice == BookingRepeat.Conflicts.Leave ) foreach ( var row in clashing ) row.IsException = true;

			if ( rows.Count > 0 || cancelled.Count > 0 )
			{
				// The old slots go first, so the unique slot index never sees the old and new rows of the same court at once.
				db.BookingSlots.RemoveRange( rows.SelectMany( b => b.Segments ).SelectMany( s => s.Slots ) );
				db.BookingSegments.RemoveRange( rows.SelectMany( b => b.Segments ) );
				await db.SaveChangesAsync();

				foreach ( var row in rows )
				{
					row.Segments.Clear();
					row.UpdatedBy = staff;
					row.UpdatedAt = now;
				}
			}

			await FillAsync( booking, true );
			foreach ( var row in follow ) await FillAsync( row, false );
			foreach ( var row in created ) await FillAsync( row, false );

			var series = await SeriesAsync();

			if ( existing is null ) db.Bookings.Add( booking );
			db.Bookings.AddRange( created );

			await db.SaveChangesAsync();

			if ( existing is null ) BookingHistory.Add( db, booking, HistoryAction.Added, null, BookingHistory.Snapshot( booking ), staff, now );
			foreach ( var row in created ) BookingHistory.Add( db, row, HistoryAction.Added, null, BookingHistory.Snapshot( row ), staff, now );
			foreach ( var row in rows ) BookingHistory.Add( db, row, HistoryAction.Modified, befores[ row ], BookingHistory.Snapshot( row ), staff, now );

			await db.SaveChangesAsync();
			await transaction.CommitAsync();

			if ( effects.Count > 0 ) await BookingClose.EmailAsync( email, site, date, input.Start, input.End, closedCourts, details.Reason!, effects );

			var done = Done( date, input, type, details, ballMachine, stretches, lines, added, effects.Count > 0 ? BookingClose.Describe( effects ) : null, RepeatFacts( series ) );
			if ( original is not null ) done = done with { Facts = [ .. done.Facts, new Fact( "Original", [ $"Cancelled: {Say( original )}, {Long( original.Date )}." ] ) ] };
			return new Result( null, null, WithPaymentDetails( done, booking ) with { Following = follow.Count } );
		}
		catch ( DbUpdateException )
		{
			return Fail( "Someone else just booked one of these courts. Court Availability above shows what's free now.", "courts" );
		}

		// Only the date open in the dialog takes its Paid; other dates keep their own, so a later lesson isn't marked paid.
		async Task FillAsync( Booking row, bool edited )
		{
			var keepAttendance = type == BookingType.Program && ( row.Type == BookingType.Program || edited && details.DropIn is not null );
			row.Start = Time( input.Start );
			row.End = Time( input.End );
			row.Type = type;
			row.PctGroup = details.Group;
			row.PctGroupId = details.Group?.Id;
			row.SiteProgramId = details.ProgramId;
			row.ProgramScheduleKey = details.ScheduleKey;
			row.ProgramLevelKey = details.LevelKey;
			row.ProgramSpecialKey = details.SpecialKey;
			row.EventId = details.EventId;
			row.ProgramName = details.ProgramName;
			row.ProgramSchedule = details.ProgramSchedule;
			row.ProgramLevel = details.ProgramLevel;
			row.ProgramSpecial = details.ProgramSpecial;
			row.CourtDisplay = details.CourtDisplay;
			row.Instructor = details.Instructor;
			row.Reason = details.Reason;
			row.BallMachine = ballMachine;
			row.BallMachineFeeCents = ballMachine ? row.BallMachineFeeCents ?? site.BallMachineFeeCents ?? 0 : null;
			if ( !ballMachine || row.BallMachineFeeCents == 0 || lines.Any( l => !l.Guest ) ) row.BallMachinePaidBy = null;
			else if ( edited && input.MachinePayment is not null )
				row.BallMachinePaidBy = input.MachinePayment switch { "Cash" => PaymentMethod.Cash, "Credit" => PaymentMethod.Credit, _ => null };
			row.Notes = string.IsNullOrWhiteSpace( input.Notes ) ? null : input.Notes.Trim();

			foreach ( var stretch in stretches )
			{
				foreach ( var number in stretch.Courts )
				{
					var segment = new BookingSegment { Booking = row, Court = courts[ number ], Start = Time( stretch.Start ), End = Time( stretch.End ) };
					segment.FillSlots( row.Date );
					row.Segments.Add( segment );
				}
			}

			if ( keepAttendance ) return;
			var players = row.Players.GroupBy( p => p.MemberId ).ToDictionary( g => g.Key, g => g.First() );
			var kept = new HashSet<BookingPlayer>();
			var sort = 0;

			foreach ( var line in lines )
			{
				var player = line.Member is not null ? players.GetValueOrDefault( line.Member.Id ) : null;

				if ( player is null )
				{
					player = new BookingPlayer { Member = line.Member ?? await GuestRowAsync( line.Name ), Name = line.Name };
					row.Players.Add( player );
				}

				if ( !line.Guest || type == BookingType.PrivateLesson ) player.GuestFeeCents = 0;
				else if ( player.IsMember || player.Id == 0 || player.CourtRateId is null ) player.GuestFeeCents = site.GuestFeeCents ?? 0;
				player.IsMember = !line.Guest;
				player.GuestFeeWaived = line.FeeWaived;
				if ( edited ) player.PaidBy = line.Paid;
				player.CourtRate = line.Rate;
				player.RateCents = line.Cents;
				player.Sort = ++sort;
				kept.Add( player );
			}

			foreach ( var gone in row.Players.Where( p => !kept.Contains( p ) ).ToList() )
			{
				row.Players.Remove( gone );
				db.BookingPlayers.Remove( gone );
			}
		}

		// The guest isn't saved yet when later dates look it up, so every date shares the one row.
		async Task<Member> GuestRowAsync( string name ) => guestRows.TryGetValue( name, out var guest ) ? guest : guestRows[ name ] = await GuestAsync( db, name, added );

		async Task<BookingSeries?> SeriesAsync()
		{
			if ( existing is null && until is not null )
			{
				var series = new BookingSeries { SiteId = site.Id, Weekdays = BookingDialog.DayFlag( date ), FirstDate = date, LastDate = later.Count > 0 ? later[ ^1 ] : date, CreatedBy = staff, CreatedAt = now };
				Rule( series );
				db.BookingSeries.Add( series );
				booking.Series = series;
				foreach ( var row in created ) row.Series = series;

				return series;
			}

			if ( existing?.SeriesId is not { } seriesId ) return null;

			if ( scope == BookingRepeat.Scope.One )
			{
				existing.IsException = true;
				return null;
			}

			var changed = rule!;
			existing.IsException = false;

			if ( date > changed.FirstDate )
			{
				var next = new BookingSeries { SiteId = site.Id, Weekdays = changed.Weekdays, FirstDate = date, LastDate = changed.LastDate, CreatedBy = staff, CreatedAt = now };
				db.BookingSeries.Add( next );
				next.SkippedDates = [ .. changed.SkippedDates.Where( d => d >= date ) ];
				changed.SkippedDates.RemoveAll( d => d >= date );
				changed.LastDate = date.AddDays( -1 );

				var moving = await db.Bookings.Where( b => b.SeriesId == seriesId && b.Date >= date && b.CancelledAt == null ).ToListAsync();
				foreach ( var row in moving ) row.Series = next;

				changed = next;
			}

			if ( until is { } last ) changed.LastDate = last;
			foreach ( var row in created ) row.Series = changed;
			Rule( changed );
			changed.SkippedDates.RemoveAll( d => d > changed.LastDate || changed.SiteProgramId is null );
			if ( changed.SkippedDates.Count > 0 ) changed.PlannedCourts = [ .. stretches.SelectMany( s => s.Courts.Select( c => new SeriesCourt( c, Time( s.Start ), Time( s.End ) ) ) ) ];

			return changed;
		}

		void Rule( BookingSeries series )
		{
			series.Start = Time( input.Start );
			series.End = Time( input.End );
			series.Type = type;
			series.PctGroup = details.Group;
			series.PctGroupId = details.Group?.Id;
			series.SiteProgramId = details.ProgramId;
			series.ProgramScheduleKey = details.ScheduleKey;
			series.ProgramLevelKey = details.LevelKey;
			series.ProgramSpecialKey = details.SpecialKey;
			series.EventId = details.EventId;
			series.ProgramName = details.ProgramName;
			series.ProgramSchedule = details.ProgramSchedule;
			series.ProgramLevel = details.ProgramLevel;
			series.ProgramSpecial = details.ProgramSpecial;
			series.CourtDisplay = details.CourtDisplay;
			series.Instructor = details.Instructor;
			series.Notes = booking.Notes;
		}

		List<Fact> RepeatFacts( BookingSeries? series )
		{
			if ( existing is null && until is not null )
			{
				List<Fact> facts = [ new( "Repeats", [ $"{BookingRepeat.Say( series! )} ({1 + created.Count} bookings)" ] ) ];
				if ( skips.Count > 0 ) facts.Add( new Fact( "Dates Skipped", [ .. skips.Select( BookingRepeat.Line ) ] ) );

				return facts;
			}

			if ( existing?.SeriesId is null ) return [];
			if ( series is null ) return [ new( "Repeats", [ "Changed this date only. The rest of the series is unchanged." ] ) ];

			var rest = follow.Count switch { 0 => "", 1 => " and the one that follows", _ => $" and the {follow.Count} that follow" };
			List<Fact> changes = [ new( "Repeats", [ $"{BookingRepeat.Say( series )}. Changed this date{rest}." ] ) ];

			if ( clashing.Count > 0 )
			{
				changes.Add( conflictChoice == BookingRepeat.Conflicts.Cancel
					? new Fact( "Conflicts Cancelled", [ .. conflicts.Select( BookingRepeat.Line ) ] )
					: new Fact( "Conflicts Left As They Were", [ .. conflicts.Select( BookingRepeat.Line ) ] ) );
			}

			if ( created.Count > 0 ) changes.Add( new Fact( "Dates Added", [ BookingRepeat.Dates( created.Select( b => b.Date ) ) ] ) );
			if ( skips.Count > 0 ) changes.Add( new Fact( "Dates Skipped", [ .. skips.Select( BookingRepeat.Line ) ] ) );
			if ( cut.Count > 0 ) changes.Add( new Fact( "Dates Cancelled", [ BookingRepeat.Dates( cut.Select( b => b.Date ) ) ] ) );

			return changes;
		}
	}

	/// <summary>Cancels <paramref name="row"/> (a soft delete) with its history row; its slots go when the context saves.</summary>
	private static void CancelRow( RtcDbContext db, Booking row, string staff, DateTime now )
	{
		var before = BookingHistory.Snapshot( row );

		db.BookingSlots.RemoveRange( row.Segments.SelectMany( s => s.Slots ) );
		row.CancelledAt = now;
		row.UpdatedBy = staff;
		row.UpdatedAt = now;
		BookingHistory.Add( db, row, HistoryAction.Deleted, before, null, staff, now );
	}

	/// <summary>Cancels a booking (a soft delete), freeing its courts, with its history row; for a series date, also every later date.</summary>
	/// <param name="anyStart">Admin: may delete a booking on a day already past.</param>
	public static async Task<Deleted> DeleteAsync( RtcDbContext db, Site site, int id, BookingRepeat.Scope scope, string staff, DateTime now, bool anyStart )
	{
		var booking = await BookingHistory.WithParts( db ).SingleOrDefaultAsync( b => b.Id == id && b.SiteId == site.Id );
		if ( booking is null || booking.CancelledAt is not null ) return new Deleted( "This booking was already deleted. The schedule shows what's booked now.", null );
		if ( !BookingDialog.CanChange( booking.Date, now, anyStart ) ) return new Deleted( "Only an Admin can delete a booking on a day that's already past.", null );

		List<Booking> rows = [ booking ];

		if ( booking.SeriesId is { } seriesId && scope == BookingRepeat.Scope.Following )
		{
			rows.AddRange( await BookingHistory.WithParts( db ).Where( b => b.SeriesId == seriesId && b.Id != booking.Id && b.CancelledAt == null && b.Date >= booking.Date ).OrderBy( b => b.Date ).ToListAsync() );

			var rule = await db.BookingSeries.SingleAsync( s => s.Id == seriesId );
			var last = booking.Date.AddDays( -1 );
			if ( last >= rule.FirstDate && last < rule.LastDate ) rule.LastDate = last;
			rule.SkippedDates.RemoveAll( d => d >= booking.Date );
		}

		foreach ( var row in rows ) CancelRow( db, row, staff, now );

		await db.SaveChangesAsync();

		var others = rows.Count - 1;
		var more = others switch { 0 => "", 1 => ", and 1 later date in the series", _ => $", and {others} later dates in the series" };

		return new Deleted( null, $"Deleted: {Say( booking )}, {Long( booking.Date )}{more}." );
	}

	/// <returns>"Reservation, Court 4, 4pm-5pm", "Hanson Group, Courts 5 and 6, 6pm-8pm": the type or its name, the courts it starts on and its whole time.</returns>
	public static string Say( Booking booking )
	{
		var title = booking.Type switch
		{
			BookingType.Pct => booking.PctGroup?.Name ?? PctGroup.DefaultLabel,
			BookingType.Program => ProgramTitle( booking.ProgramName, booking.ProgramLevel ) ?? TypeName( booking.Type ),
			_ => TypeName( booking.Type )
		};

		var first = booking.Segments.Where( s => s.Start == booking.Start ).Select( s => s.Court.Number ).Distinct().Order().ToList();

		return $"{title}, {( first.Count == 0 ? "no court" : CourtsSay( first ) )}, {Range( Minutes( booking.Start ), Minutes( booking.End ) )}";
	}

	/// <returns>A booking worded as Booking Saved words it, for a sign-in that may only look at it.</returns>
	public static Saved Describe( Booking booking )
	{
		var stretches = booking.Segments
			.GroupBy( s => ( s.Start, s.End ) )
			.OrderBy( g => g.Key.Start )
			.Select( g => new Stretch( Minutes( g.Key.Start ), Minutes( g.Key.End ), [ .. g.Select( s => s.Court.Number ).Distinct().Order() ] ) )
			.ToList();

		var lines = booking.Players.Where( p => p.CourtRate is not null || booking.Type == BookingType.PrivateLesson )
			.OrderBy( p => p.Sort )
			.Select( p => new Line( p.Member, p.Name, p.CourtRate!, p.RateCents, !p.IsMember, p.GuestFeeWaived, p.PaidBy ) )
			.ToList();

		var input = new Input( "", Minutes( booking.Start ), Minutes( booking.End ), null, [], [], booking.BallMachine, null, null, null, null, booking.Notes, false );
		var details = new Detail( null, booking.PctGroup, booking.ProgramName, booking.Instructor, booking.Reason, booking.ProgramSchedule, booking.ProgramLevel, booking.CourtDisplay, ProgramSpecial: booking.ProgramSpecial );
		List<Fact> repeat = booking.Series is { } series ? [ new( "Repeats", [ BookingRepeat.Say( series ) ] ) ] : [];

		return WithPaymentDetails( Done( booking.Date, input, booking.Type, details, booking.BallMachine, stretches, lines, [], null, repeat ), booking );
	}

	private static Saved WithPaymentDetails( Saved saved, Booking booking )
	{
		if ( booking.Type == BookingType.Program && booking.Players.Count > 0 )
			return saved with { Facts = [ .. saved.Facts, new Fact( "Who Showed Up", [ .. booking.Players.OrderBy( p => p.Sort ).Select( p => BookingHistory.Player( booking, p ) ) ] ) ] };
		var fee = booking.MachineCharge( null );
		if ( fee == 0 ) return saved;
		var paid = booking.BallMachinePaidBy is { } by ? $"paid by {by}" : "unpaid";
		return saved with { Facts = [ .. saved.Facts, new Fact( "Ball Machine Payment", [ $"{ProgramCost.Money( fee )}, {paid}" ] ) ] };
	}

	public static async Task<Result> AppendAttendanceAsync( RtcDbContext db, Site site, AttendanceInput input, string staff, DateTime now )
	{
		await using var transaction = await db.Database.BeginTransactionAsync();
		var booking = await BookingHistory.WithParts( db ).Include( b => b.SiteProgram ).SingleOrDefaultAsync( b => b.Id == input.BookingId && b.SiteId == site.Id && b.CancelledAt == null && !b.MovedInside );
		if ( booking is not { Type: BookingType.Program, SiteProgram: { RecordDropInNames: true } program } || booking.Date >= DateOnly.FromDateTime( now ) )
			return Fail( "Reopen a past drop-in class to add attendance.", "players" );

		var before = BookingHistory.Snapshot( booking );
		if ( await ApplyAttendanceAsync( db, booking, program, input.Players, [], input.Confirmed, appendOnly: true ) is { } issue ) return issue;
		booking.UpdatedAt = now;
		booking.UpdatedBy = staff;
		BookingHistory.Add( db, booking, HistoryAction.Modified, before, BookingHistory.Snapshot( booking ), staff, now );
		await db.SaveChangesAsync();
		await transaction.CommitAsync();
		return new Result( null, null, Describe( booking ) );
	}

	private static async Task<Result?> ApplyAttendanceAsync( RtcDbContext db, Booking booking, SiteProgram program, IReadOnlyList<PlayerInput> inputs, List<string> added, bool confirmed, bool appendOnly )
	{
		if ( program.PriceCents is not { } price || !string.Equals( program.PriceUnit, "Visit", StringComparison.OrdinalIgnoreCase ) )
			return Fail( "Set the program's Price per Visit before recording attendance.", "program" );
		if ( inputs.Any( p => p.PaidBy is not ( null or nameof( PaymentMethod.Cash ) or nameof( PaymentMethod.Credit ) ) ) )
			return Fail( "Choose Cash or Credit, or leave the attendee unpaid.", "players" );
		var ids = inputs.Select( p => p.MemberId ).OfType<int>().Distinct().ToList();
		var members = await db.Members.Include( m => m.Memberships ).Where( m => ids.Contains( m.Id ) && m.MergedIntoMemberId == null ).ToDictionaryAsync( m => m.Id );
		if ( ids.Count != members.Count ) return Fail( "An attendee is no longer on the member list. Pick them again.", "players" );
		var names = inputs.Where( p => p.MemberId is null ).Select( p => TitleCase( p.Name ) ).Distinct().ToList();
		if ( names.Any( name => !name.Contains( ' ' ) ) ) return Fail( "Type a first and last name for each new guest.", "players" );
		if ( !confirmed && names.Count > 0 ) return new Result( null, new Check( [], [ .. names.Select( name => new CheckGuest( LastFirst( name ), true, false ) ) ] ), null );
		var guests = new Dictionary<string, Member>();
		foreach ( var name in names ) guests.Add( name, await GuestAsync( db, name, added ) );

		var original = booking.Players.ToList();
		var byMember = original.ToDictionary( p => p.Member );
		var kept = new HashSet<Member>();
		var sort = original.Count == 0 ? 0 : original.Max( p => p.Sort );
		foreach ( var input in inputs )
		{
			var member = input.MemberId is { } id ? members[ id ] : guests[ TitleCase( input.Name ) ];
			if ( !kept.Add( member ) ) continue;
			if ( !byMember.TryGetValue( member, out var attendee ) )
			{
				var isMember = member.Memberships.Any( m => m.SiteId == program.SiteId );
				attendee = new BookingPlayer { Member = member, Name = $"{member.FirstName} {member.LastName}", IsMember = isMember, RateCents = isMember ? price : program.PublicPriceCents ?? price, Sort = ++sort };
				booking.Players.Add( attendee );
			}
			else if ( appendOnly ) continue;
			attendee.PaidBy = input.PaidBy switch { nameof( PaymentMethod.Cash ) => PaymentMethod.Cash, nameof( PaymentMethod.Credit ) => PaymentMethod.Credit, _ => null };
		}
		if ( !appendOnly )
		{
			foreach ( var gone in original.Where( p => !kept.Contains( p.Member ) ) )
			{
				booking.Players.Remove( gone );
				db.BookingPlayers.Remove( gone );
			}
		}
		return null;
	}

	/// <summary>A type's own fields, trimmed, with blanks as null; a PCT booking's group is null for No Group.</summary>
	/// <param name="ProgramName">The program's or event's current name, or a typed name; <paramref name="ProgramSchedule"/> and <paramref name="ProgramLevel"/> likewise.</param>
	private sealed record Detail( Problem? Problem, PctGroup? Group = null, string? ProgramName = null, string? Instructor = null, string? Reason = null, string? ProgramSchedule = null, string? ProgramLevel = null, string? CourtDisplay = null,
		int? ProgramId = null, string? ScheduleKey = null, string? LevelKey = null, int? EventId = null, SiteProgram? DropIn = null, string? SpecialKey = null, string? ProgramSpecial = null );

	/// <returns><paramref name="details"/> with the picked program's or event's current names, or the problem when it was deleted meanwhile; a typed name as it is.</returns>
	/// <param name="existing">The booking being edited: a program, level, schedule or event it already has stays allowed after a delete.</param>
	private static async Task<Detail> LinkAsync( RtcDbContext db, Site site, Detail details, Booking? existing )
	{
		const string again = "Choose the class or program again: what was picked was deleted meanwhile.";

		if ( details.ProgramId is { } programId )
		{
			var kept = existing?.SiteProgramId == programId;
			var program = await db.SitePrograms.AsNoTracking().SingleOrDefaultAsync( p => p.Id == programId && p.SiteId == site.Id && ( !p.IsDeleted || kept ) );
			if ( program is null ) return details with { Problem = new Problem( again, "program" ) };
			if ( program.Levels.Count > 1 && details.LevelKey is null && !( kept && existing!.ProgramLevelKey is null ) )
				return details with { Problem = new Problem( "Choose a level for this program.", "program" ) };

			var schedule = details.ScheduleKey is not { } scheduleKey ? null
				: program.Schedules.FirstOrDefault( s => s.Key == scheduleKey )?.Name ?? ( kept && existing!.ProgramScheduleKey == scheduleKey ? existing.ProgramSchedule : null );
			var level = details.LevelKey is not { } levelKey ? null
				: program.Levels.FirstOrDefault( l => l.Key == levelKey )?.Name ?? ( kept && existing!.ProgramLevelKey == levelKey ? existing.ProgramLevel : null );
			var special = details.SpecialKey is not { } specialKey ? null
				: program.Schedules.FirstOrDefault( s => s.Key == details.ScheduleKey )?.Hours.FirstOrDefault( r => r.Key == specialKey
					&& r.Cells.Any( c => c.Times.Count > 0 && ( details.LevelKey is null || c.LevelKey == details.LevelKey ) ) )?.Label
					?? ( kept && existing!.ProgramSpecialKey == specialKey ? existing.ProgramSpecial : null );
			if ( ( details.ScheduleKey is not null && schedule is null ) || ( details.LevelKey is not null && level is null ) || ( details.SpecialKey is not null && special is null ) )
				return details with { Problem = new Problem( again, "program" ) };

			return details with { ProgramName = program.Name, ProgramSchedule = schedule, ProgramLevel = level, ProgramSpecial = special, EventId = null, DropIn = program.RecordDropInNames ? program : null };
		}

		if ( details.EventId is { } eventId )
		{
			var kept = existing?.EventId == eventId;
			var title = await db.Events.Where( e => e.Id == eventId && ( e.SiteId == null || e.SiteId == site.Id ) && ( !e.IsDeleted || kept ) ).Select( e => e.Title ).SingleOrDefaultAsync();
			if ( title is null ) return details with { Problem = new Problem( again, "program" ) };

			return details with { ProgramName = title, ScheduleKey = null, LevelKey = null };
		}

		return details;
	}

	/// <returns>"Junior Development - Red Ball", the program as the schedule shows it; null with no program.</returns>
	public static string? ProgramTitle( string? name, string? level ) => name is null ? null : level is null ? name : $"{name} - {level}";

	/// <returns>"Instructional Leagues - Evenings - 3.5", with a special day's label last.</returns>
	public static string? ProgramFull( string? name, string? schedule, string? level, string? special ) =>
		name is null ? null : string.Join( " - ", new[] { name, schedule, level, special }.Where( p => p is not null ) );

	/// <returns>Reservation and Private Lesson take players; the other types don't (RTC-04).</returns>
	private static bool TakesPlayers( BookingType type ) => type is BookingType.Reservation or BookingType.PrivateLesson;

	private static Detail Details( BookingType type, Input input )
	{
		(string? Value, string? Field, string? Label) text = type switch
		{
			BookingType.Program => ( input.ProgramName, "program", "Class or Program" ),
			BookingType.PrivateLesson => ( input.Instructor, "instructor", "Instructor" ),
			BookingType.Closed => ( input.Reason, "reason", "Reason" ),
			_ => ( null, null, null )
		};

		var value = Trimmed( text.Value );
		if ( value?.Length > TextLimit ) return new Detail( new Problem( $"Keep the {text.Label} to {TextLimit} characters or fewer.", text.Field ) );

		var display = Trimmed( input.CourtDisplay );
		if ( type == BookingType.Program && display?.Length > TextLimit ) return new Detail( new Problem( $"Keep the Court Display to {TextLimit} characters or fewer.", "display" ) );

		return type switch
		{
			BookingType.Program when input.ProgramId is { } programId => new Detail( null, CourtDisplay: display, ProgramId: programId, ScheduleKey: Trimmed( input.ScheduleKey ), LevelKey: Trimmed( input.LevelKey ), SpecialKey: Trimmed( input.SpecialKey ) ),
			BookingType.Program when input.EventId is { } eventId => new Detail( null, CourtDisplay: display, EventId: eventId ),
			BookingType.Program when value is null => new Detail( new Problem( "Choose a class or program, or type its name.", "program" ) ),
			BookingType.Program => new Detail( null, ProgramName: value, CourtDisplay: display ),
			BookingType.PrivateLesson => new Detail( null, Instructor: value ),
			BookingType.Closed when value is null => new Detail( new Problem( "Type why the court is closed, e.g. Net repair.", "reason" ) ),
			BookingType.Closed => new Detail( null, Reason: value ),
			_ => new Detail( null )
		};

		static string? Trimmed( string? text ) => string.IsNullOrWhiteSpace( text ) ? null : text.Trim();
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
	/// <param name="except">The booking being edited, whose own players don't count.</param>
	/// <param name="sayDate">Several dates are checked (a series), so each line names its date.</param>
	private static async Task<IReadOnlyList<string>> BookedAsync( RtcDbContext db, Site site, DateOnly date, Input input, List<Line> lines, int? except, bool sayDate )
	{
		var on = sayDate ? $" on {Long( date )}" : "";
		var ids = lines.Where( l => l.Member is not null ).Select( l => l.Member!.Id ).ToList();
		if ( ids.Count == 0 ) return [];

		var start = Time( input.Start );
		var end = Time( input.End );

		var rows = await db.BookingPlayers.AsNoTracking()
			.Where( p => ids.Contains( p.MemberId ) && p.BookingId != except && p.Booking.Date == date && p.Booking.CancelledAt == null && !p.Booking.MovedInside && p.Booking.Start < end && p.Booking.End > start )
			.Select( p => new { p.MemberId, p.Booking.Start, p.Booking.End, p.Booking.SiteId, Site = p.Booking.Site.Name, Courts = p.Booking.Segments.Select( s => s.Court.Number ).ToList() } )
			.ToListAsync();

		return [ .. lines
			.Where( l => l.Member is not null )
			.SelectMany( l => rows.Where( r => r.MemberId == l.Member!.Id ).Take( 1 ).Select( r =>
				$"{l.Name} is already booked {Range( Minutes( r.Start ), Minutes( r.End ) )} on {( r.SiteId == site.Id ? "" : $"the {r.Site} " )}{CourtsSay( [ .. r.Courts.Distinct().Order() ] )}{on}. Book them here too?" ) ) ];
	}

	/// <returns>The first chosen court another booking holds, naming that booking; null when every court is free.</returns>
	private static async Task<string?> ClashAsync( RtcDbContext db, Site site, DateOnly date, List<Stretch> stretches, int? except ) =>
		ClashText( await StaffBookings.ListAsync( db, site.Id, date, except ), stretches ) is { } clash ? $"{clash}. Court Availability above shows what's free." : null;

	/// <returns>"Court 5 is already booked 4pm-5pm: Reservation (Pat Quinlan)" for the first chosen court one of <paramref name="items"/> holds; null when none does.</returns>
	public static string? ClashText( IReadOnlyList<CourtSchedule.Item> items, IReadOnlyList<Stretch> stretches )
	{
		foreach ( var stretch in stretches )
		{
			foreach ( var court in stretch.Courts )
			{
				var hit = items.FirstOrDefault( i => i.Court == court && Minutes( i.Start ) < stretch.End && Minutes( i.End ) > stretch.Start );
				if ( hit is null ) continue;

				return $"Court {court} is already booked {Range( Minutes( hit.Start ), Minutes( hit.End ) )}: {hit.Title}{( hit.Who is null ? "" : $" ({hit.Who})" )}";
			}
		}

		return null;
	}

	/// <returns>Why a ball machine can't be added: none this season, or every one already booked at some time the booking covers; null when one is free.</returns>
	private static async Task<string?> MachineProblemAsync( RtcDbContext db, Site site, DateOnly date, Input input, int? except )
	{
		var allowed = await BookingDialog.MachineCountAsync( db, site.Id, date );
		if ( allowed == 0 ) return $"The {site.Name} has no ball machine this season. Turn Ball Machine off to save.";

		var machines = await BookingDialog.MachinesAsync( db, site.Id, date, except );

		for ( var minute = input.Start; minute < input.End; minute += CourtDay.SlotMinutes )
		{
			var busy = machines.Where( m => m.Start <= minute && minute < m.End ).ToList();
			if ( busy.Count < allowed ) continue;

			var which = allowed == 1 ? "The ball machine is" : allowed == 2 ? "Both ball machines are" : $"All {allowed} ball machines are";

			return $"{which} booked {Range( busy.Max( m => m.Start ), busy.Min( m => m.End ) )} on {CourtsSay( [ .. busy.SelectMany( m => m.Courts ).Distinct().Order() ] )}.";
		}

		return null;
	}

	private static async Task<Member> GuestAsync( RtcDbContext db, string name, List<string> added )
	{
		var space = name.LastIndexOf( ' ' );
		var first = name[ ..space ];
		var last = name[ ( space + 1 ).. ];

		var existing = await db.Members.FirstOrDefaultAsync( m => m.MergedIntoMemberId == null
			&& !m.Memberships.Any()
			&& m.FirstName.ToLower() == first.ToLower() && m.LastName.ToLower() == last.ToLower() );
		if ( existing is not null ) return existing;

		var guest = new Member { FirstName = first, LastName = last };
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

	/// <param name="repeat">The Repeats line, and a new series' skipped dates.</param>
	private static Saved Done( DateOnly date, Input input, BookingType type, Detail details, bool ballMachine, List<Stretch> stretches, List<Line> lines, List<string> added, BookingClose.Closing? closing, IReadOnlyList<Fact> repeat )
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
			case BookingType.Pct: facts.Add( new Fact( "Group", [ BookingHistory.GroupName( details.Group ) ] ) ); break;
			case BookingType.Program:
				facts.Add( new Fact( "Program", [ ProgramFull( details.ProgramName, details.ProgramSchedule, details.ProgramLevel, details.ProgramSpecial )! ] ) );
				if ( details.CourtDisplay is not null ) facts.Add( new Fact( "Court Display", [ details.CourtDisplay ] ) );
				break;
			case BookingType.PrivateLesson: facts.Add( new Fact( "Instructor", [ details.Instructor ?? "None" ] ) ); break;
			case BookingType.Closed when details.Reason is not null: facts.Add( new Fact( "Reason", [ details.Reason ] ) ); break;
		}

		if ( lines.Count > 0 ) facts.Add( new Fact( lines.Count == 1 ? "Player" : "Players", [ .. lines.Select( RateLine ) ] ) );
		if ( added.Count > 0 ) facts.Add( new Fact( "Guests Added", [ $"{string.Join( "; ", added )} (found by name next time)" ] ) );
		if ( type == BookingType.Reservation ) facts.Add( new Fact( "Ball Machine", [ ballMachine ? "Yes" : "No" ] ) );

		facts.AddRange( repeat );

		if ( !string.IsNullOrWhiteSpace( input.Notes ) ) facts.Add( new Fact( "Desk Notes", [ input.Notes.Trim() ] ) );
		if ( closing is not null ) facts.AddRange( BookingClose.Facts( closing ) );

		return new Saved(
			lead,
			stretches.Count == 1 ? [] : [ .. stretches.Select( s => $"At {Clock( s.Start )}, use {CourtsSay( s.Courts )}" ) ],
			facts
		);

		string RateLine( Line l )
		{
			if ( l.Rate is null ) return $"{l.Name}: Private Lesson, {Money( (int)Math.Round( (decimal)l.Cents / lines.Count ) )}{( l.Paid is { } by ? $", paid {by}" : ", not paid" )}";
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

	/// <returns>"4pm-5:30pm".</returns>
	private static string Range( int from, int to ) => OpenTimes.Range( from, to );

	private static TimeOnly Time( int minutes ) => new( minutes / 60 % 24, minutes % 60 );

	private static int Minutes( TimeOnly time ) => time.Hour * 60 + time.Minute;

	private static Result Fail( string message, string? field ) => new( new Problem( message, field ), null, null );
}
