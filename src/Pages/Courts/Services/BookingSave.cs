using System.Globalization;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Courts;

/// <summary>Saves a booking of any type from the booking dialog: RTC-04's save checks, the conflict and ball machine checks with the insert in one transaction, then what Booking Saved shows.</summary>
public static class BookingSave
{
	/// <param name="MemberId">Null for a guest typed in the dialog, saved from <paramref name="Name"/>.</param>
	/// <param name="Custom">The hourly price typed for a Custom rate, e.g. "15" or "$15.50".</param>
	/// <param name="PaidBy">A <see cref="PaymentMethod"/> name or null.</param>
	/// <param name="PaidByMemberId">As <see cref="BookingPlayer.PaidByMemberId"/>.</param>
	public sealed record PlayerInput( int? MemberId, string? Name, int RateId, string? Custom, bool GuestFeeWaived, string? PaidBy, int? PaidByMemberId = null );

	/// <param name="Start">Minutes after midnight; each segment runs to the next one's start, the last to the booking's end.</param>
	public sealed record SegmentInput( int Start, IReadOnlyList<int> Courts );

	/// <param name="Start">Minutes after midnight.</param>
	/// <param name="Type">A <see cref="BookingType"/> name; null is a Reservation.</param>
	/// <param name="GroupId">Permanent Court Time's <see cref="PctGroup"/>; null is No Group.</param>
	/// <param name="ProgramName">Class / Program's program, picked or typed.</param>
	/// <param name="Instructor">Private Lesson's instructor; blank for none.</param>
	/// <param name="Reason">Closed's public reason; required for Closed.</param>
	/// <param name="Confirmed">Staff answered Save's confirm, so players already booked and guests to add or with the fee waived are accepted.</param>
	/// <param name="BookingId">The booking Edit Booking changes; null for a new one. A <paramref name="Date"/> other than its own moves it there in place, keeping its id, players and series.</param>
	/// <param name="RepeatUntil">"yyyy-MM-dd": a new booking repeats through this date; null for no repeat.</param>
	/// <param name="Scope">Editing a series date: "following" changes only Court Display and Desk Notes, on this date and every later one; anything else is this one.</param>
	/// <param name="ProgramId">Class / Program's picked program; null for an event or a typed name.</param>
	/// <param name="ScheduleKey">The picked program's schedule, when it has several.</param>
	/// <param name="LevelKey">The picked program's level; null for the program alone.</param>
	/// <param name="EventId">Class / Program's picked club event.</param>
	/// <param name="CourtDisplay">Class / Program's public line under its name; blank for none.</param>
	/// <param name="SpecialKey">The picked program's special day; null for a regular class.</param>
	/// <param name="Reschedule">The save comes from Reschedule, the only way a booking's <paramref name="Date"/> changes.</param>
	/// <param name="Repeat">With <paramref name="RepeatUntil"/>: "monthly" for this date's weekday of the month (the first Monday); "weekly" or null for every week.</param>
	/// <param name="BringingGuest">A member's Reservation: the member brings guests who check in and pay at the desk. Staff can only turn it off.</param>
	public sealed record Input( string Date, int Start, int End, string? Type, IReadOnlyList<SegmentInput> Segments, IReadOnlyList<PlayerInput> Players, bool BallMachine, int? GroupId, string? ProgramName, string? Instructor, string? Reason, string? Notes, bool Confirmed, int? BookingId = null, string? RepeatUntil = null, string? Scope = null, int? ProgramId = null, string? ScheduleKey = null, string? LevelKey = null, int? EventId = null, string? CourtDisplay = null, string? MachinePayment = null, string? SpecialKey = null, bool Reschedule = false, string? Repeat = null, bool BringingGuest = false );

	/// <param name="BookingId">The booking to delete.</param>
	/// <param name="Scope">A series date: "one" or "following".</param>
	/// <param name="Reason">The delete confirm's Reason, for the audit row; blank for none.</param>
	public sealed record DeleteInput( int BookingId, string? Scope = null, string? Reason = null );

	public const int ReasonLimit = 500;

	public sealed record AttendanceInput( int BookingId, IReadOnlyList<PlayerInput> Players, bool Confirmed );

	/// <param name="Problem">Why it wasn't deleted; null once it is.</param>
	/// <param name="Message">"Deleted: Reservation, Court 4, 4pm-5pm, Sunday, November 29."</param>
	public sealed record Deleted( string? Problem, string? Message );

	public const int TextLimit = 100;

	/// <param name="Field">What the dialog focuses: "start", "courts", "players", "custom:{player index}", "group", "program", "instructor", "reason", or <see cref="ClashField"/>; null for none.</param>
	public sealed record Problem( string Message, string? Field );

	/// <param name="Name">"Quinlan, Pat".</param>
	public sealed record CheckGuest( string Name, bool ToAdd, bool FeeWaived );

	/// <param name="Booked">"Pat Quinlan is already booked 4pm-5pm on Court 3. Book them here too?"</param>
	/// <param name="Closing">A Closed booking's cancelled and shortened bookings and who to tell; null otherwise.</param>
	/// <param name="Skipped">The new dates a series can't take, "Wednesday, December 23: closed"; left out when it saves.</param>
	/// <param name="Full">A drop-in class recorded past its Maximum Drop-Ins: "10 of 8 spots filled"; null otherwise.</param>
	/// <param name="Payments">Guests whose paying member is coming off the booking, a sentence each; null for none.</param>
	public sealed record Check( IReadOnlyList<string> Booked, IReadOnlyList<CheckGuest> Guests, BookingClose.Closing? Closing = null, IReadOnlyList<string>? Skipped = null, string? Full = null, IReadOnlyList<string>? Payments = null );

	public sealed record Fact( string Label, IReadOnlyList<string> Lines );

	/// <param name="Lead">The sentence staff read to the caller.</param>
	/// <param name="Moves">"At 4:00pm, use Court 4" per stretch when the booking changes courts; empty otherwise.</param>
	/// <param name="Following">How many later series dates changed with this one.</param>
	/// <param name="NoCaller">Not a reservation still to come, so there's no caller to tell: Date, Time and Court lead the facts instead.</param>
	public sealed record Saved( string Lead, IReadOnlyList<string> Moves, IReadOnlyList<Fact> Facts, int Following = 0, bool NoCaller = false );

	/// <summary>Exactly one is set: why it can't save, what staff must confirm first, or what was saved.</summary>
	public sealed record Result( Problem? Problem, Check? Check, Saved? Saved );

	/// <param name="Start">Minutes after midnight.</param>
	public sealed record Stretch( int Start, int End, IReadOnlyList<int> Courts );

	/// <summary>A guest whose recorded payer comes off the booking.</summary>
	private sealed record PayerChange( string Guest, string Payer, PaymentMethod Was )
	{
		public string Ask => Was == PaymentMethod.Charge ? $"{Guest} will be unpaid again. The charge to {Payer} comes off." : $"{Guest} stays paid {Was}, but {Payer} will no longer show as the payer.";
		public string Done => Was == PaymentMethod.Charge ? $"{Guest} is unpaid again. The charge to {Payer} came off." : $"{Guest} is still paid {Was}. {Payer} no longer shows as the payer.";
	}

	/// <param name="now">Each kept player's payment as it will save, by member id. A guest staff gave another payment is left out.</param>
	private static List<PayerChange> PayerChanges( IReadOnlyCollection<BookingPlayer> had, IReadOnlyDictionary<int, (PaymentMethod? Paid, int? PayerId)> now, IReadOnlySet<int> payers ) =>
	[
		.. from guest in had
			where guest is { PaidBy: not null, PaidByMemberId: { } payer } && !payers.Contains( payer )
				&& now.TryGetValue( guest.MemberId, out var after ) && after == BookingParts.Settle( guest.PaidBy, guest.PaidByMemberId, true, payers )
			orderby guest.Sort
			select new PayerChange( guest.Name, had.FirstOrDefault( p => p.MemberId == guest.PaidByMemberId )?.Name ?? "a member", guest.PaidBy!.Value )
	];

	private static Saved WithPayerChanges( Saved saved, List<PayerChange> changes ) =>
		changes.Count == 0 ? saved : saved with { Facts = [ .. saved.Facts, new Fact( "Guest Payments Changed", [ .. changes.Select( c => c.Done ) ] ) ] };

	private sealed record Line( Member? Member, string Name, CourtRate? Rate, int Cents, bool Guest, bool FeeWaived, PaymentMethod? Paid, int? PayerId, string? Payer );

	/// <param name="staff">The signed-in staff member's email, for <see cref="Booking.CreatedBy"/>.</param>
	/// <param name="now">Club time.</param>
	/// <param name="admin">Admin: no limit on how many days back a booking can be made or changed (<see cref="BookingDialog.StaffPastDays"/> for other staff).</param>
	/// <param name="email">Emails the Reservation players a Closed booking cancels or shortens.</param>
	/// <param name="account">The staff member for audit rows, as <see cref="BookingAudits.Account"/> words it; null uses <paramref name="staff"/>.</param>
	/// <param name="byMember">The signed-in member saving their own reservation (<see cref="MemberBooking.SaveAsync"/> checks it first); null for staff, whose save confirms a member's booking.</param>
	/// <param name="auditReason">The changed booking's audit row Reason (<see cref="BookingRelease"/>); null for none.</param>
	public static async Task<Result> SaveAsync( RtcDbContext db, EmailOutbox email, Site site, Input input, string staff, DateTime now, bool admin, string? account = null, int? byMember = null, string? bcc = null, string? auditReason = null )
	{
		Booking? existing = null;
		DateOnly date;
		var moving = false;
		var who = account ?? staff;

		if ( input.BookingId is { } bookingId )
		{
			existing = await BookingParts.WithParts( db ).SingleOrDefaultAsync( b => b.Id == bookingId && b.SiteId == site.Id );
			if ( existing is null ) return Fail( "This booking was deleted meanwhile. Close the dialog to see the schedule now.", null );

			date = existing.Date;
			if ( !BookingDialog.CanChange( date, now, admin ) ) return Fail( PastLimit( "change a booking on" ), null );
			if ( Ended( date, Minutes( existing.End ), now ) && ( input.Type ?? nameof( BookingType.Reservation ) ) != existing.Type.ToString() ) return Fail( "A booking that's already over keeps its type.", null );
			if ( existing.SeriesId is not null && BookingRepeat.ParseScope( input.Scope ) == BookingRepeat.Scope.Following ) return await SaveFollowingAsync( db, existing, input, staff, who, now );

			if ( DateOnly.TryParseExact( input.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var moveTo ) && moveTo != date )
			{
				if ( !input.Reschedule ) return Fail( "A booking's date changes only with Reschedule on the Outside Hours list.", null );
				if ( Ended( date, Minutes( existing.End ), now ) || moveTo < DateOnly.FromDateTime( now ) ) return Fail( "A booking's date can only change before it has ended, and only to today or later.", null );
				if ( moveTo > WeekStrip.LastDate ) return Fail( "Choose a day within the booking window.", null );

				date = moveTo;
				moving = true;
			}
		}
		else
		{
			if ( !DateOnly.TryParseExact( input.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date ) ) return Fail( "Choose a day for the booking.", null );
			if ( !BookingDialog.CanChange( date, now, admin ) ) return Fail( PastLimit( "book on" ), null );
		}

		var movedFrom = moving ? $"{Say( existing! )}, {Long( existing!.Date )}." : null;
		var emailed = existing is null ? null : BookingEmails.Take( existing );
		var audited = existing is null ? null : BookingAudits.Take( existing );

		if ( !Enum.TryParse<BookingType>( input.Type ?? nameof( BookingType.Reservation ), out var type ) || !Enum.IsDefined( type ) ) return Fail( "Choose a type for the booking.", null );

		var day = await CourtDay.LoadAsync( db, site, date );
		if ( Shape( input, day, type, byMember is null ) is { } shape ) return new Result( shape, null, null );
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

		if ( existing is not null && Ended( existing.Date, Minutes( existing.End ), now ) && LockedChange( existing, type, input, details ) is { } locked ) return Fail( locked, null );

		var except = existing?.Id;

		// Only a new booking repeats; a series date is edited on its own and stays in its series.
		DateOnly? until = null;
		BookingSeries? repeat = null;

		if ( existing is null && !string.IsNullOrWhiteSpace( input.RepeatUntil ) )
		{
			if ( !BookingRepeat.Repeats( type ) ) return Fail( $"A {TypeName( type )} doesn't repeat. Choose Does Not Repeat.", "repeat" );
			repeat = BookingRepeat.Rule( input.Repeat, date );
			if ( repeat is null ) return Fail( "Choose how the booking repeats.", "repeat" );

			var parsed = DateOnly.TryParseExact( input.RepeatUntil, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var last );
			if ( !parsed || last <= date ) return Fail( $"Choose an Until date after {Long( date )}.", "until" );

			var max = await BookingRepeat.MaxUntilAsync( db, site.Id, date );
			if ( last > max ) return Fail( $"A series can't run past the season's last date. Choose an Until date by {max.ToString( "MMMM d, yyyy", CultureInfo.InvariantCulture )}.", "until" );

			until = last;
		}

		var stretches = Stretches( input );
		var lines = new List<Line>();
		var players = TakesPlayers( type ) ? input.Players : [];
		var ballMachine = type == BookingType.Reservation && input.BallMachine;
		input = input with { BringingGuest = type == BookingType.Reservation && input.BringingGuest && ( byMember is not null || existing?.BringingGuest == true ) };
		if ( input.MachinePayment is not (null or "Unpaid" or "Cash" or "Credit") ) return Fail( "Choose Cash, Credit or Unpaid for the ball machine.", null );
		var had = existing?.Players.GroupBy( p => p.MemberId ).ToDictionary( g => g.Key, g => g.First() ) ?? [];
		var hadRates = had.Values.Select( p => p.CourtRateId ).ToList();
		var lessonPrices = type == BookingType.PrivateLesson ? await LessonPrices.LoadAsync( db ) : null;

		var rates = await db.CourtRates
			.Where( r => r.SiteId == site.Id && ( !r.IsDeleted || hadRates.Contains( r.Id ) ) && r.Kind != CourtRateKind.Pct )
			.ToDictionaryAsync( r => r.Id );

		var ids = players.Where( p => p.MemberId is not null ).Select( p => p.MemberId!.Value ).Distinct().ToList();
		var members = await db.Members.Include( m => m.Memberships ).Where( m => ids.Contains( m.Id ) && m.MergedIntoMemberId == null ).ToDictionaryAsync( m => m.Id );
		var payers = members.Values.Where( m => m.Memberships.Any( s => s.SiteId == site.Id ) ).Select( m => m.Id ).ToHashSet();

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
			var (paid, payerId) = BookingParts.Settle( BookingParts.Method( player.PaidBy ), player.PaidByMemberId, guest, payers );
			var payer = payerId is { } by ? $"{members[ by ].FirstName} {members[ by ].LastName}" : null;

			// A player kept on their rate keeps the price they were booked at, and a rate since deleted or no longer offered stays allowed for them.
			var before = member is null ? null : had.GetValueOrDefault( member.Id );
			if ( lessonPrices is not null )
			{
				var minutes = input.End - input.Start;
				var keep = existing?.Type == BookingType.PrivateLesson && before is { CourtRateId: null }
					&& before.IsMember == !guest && ( existing.End - existing.Start ).TotalMinutes == minutes;
				var price = keep ? before!.RateCents : lessonPrices.Amount( !guest, minutes );
				if ( price is null ) return Fail( $"Set the {( guest ? "public" : "member" )} Private Lessons price before booking {name}.", "players" );
				lines.Add( new Line( member, name, null, price.Value, guest, false, paid, payerId, payer ) );
				continue;
			}
			if ( !rates.TryGetValue( player.RateId, out var rate ) ) return Fail( $"Choose a rate for {name}.", "players" );
			if ( type == BookingType.BirthdayParty && rate.Kind != CourtRateKind.Custom ) return Fail( $"A birthday party's hosts take the Custom rate. Choose Custom for {name}.", "players" );
			var keptRate = before?.CourtRateId == rate.Id;

			if ( !keptRate && ( rate.IsDeleted || !BookingDialog.IsOffered( rate, date ) ) ) return Fail( $"{rate.Name} isn't offered on {Long( date )}. Choose another rate for {name}.", "players" );

			var cents = keptRate ? before!.RateCents : rate.HourlyCents ?? 0;

			if ( rate.Kind == CourtRateKind.Custom )
			{
				if ( Price( player.Custom ) is not { } custom ) return Fail( $"Type an hourly price for {name}'s Custom rate, e.g. 15 or $15.50.", $"custom:{k}" );

				cents = custom;
			}

			lines.Add( new Line( member, name, rate, cents, guest, guest && player.GuestFeeWaived, paid, payerId, payer ) );
		}

		var payerChanges = existing is null ? [] : PayerChanges( existing.Players, lines.Where( l => l.Member is not null ).ToDictionary( l => l.Member!.Id, l => ( l.Paid, l.PayerId ) ), payers );
		var closedCourts = type == BookingType.Closed ? stretches[ 0 ].Courts : [];

		if ( existing is { Type: BookingType.Program, Players.Count: > 0 } && ( type != BookingType.Program || existing.SiteProgramId != details.ProgramId ) )
		{
			return Fail( "Remove the recorded names (Record Who Showed Up) before changing the program or booking type.", "program" );
		}
		if ( type == BookingType.Program && input.Players.Count > 0 && details.DropIn is null )
		{
			return Fail( "This program does not record drop-in names. Reopen the booking before saving.", "program" );
		}

		List<DateOnly> later = until is { } through ? BookingRepeat.Later( repeat!, date, through ) : [];

		if ( !input.Confirmed )
		{
			var closing = type == BookingType.Closed ? await BookingClose.FindAsync( db, site.Id, date, input.Start, input.End, closedCourts, except ) : [];
			var skipped = await BookingRepeat.SkipsAsync( db, site, later, input.Start, input.End, stretches, [] );

			List<(DateOnly Date, int? Id)> dates =
			[
				( date, except ),
				.. later.Where( d => skipped.All( s => s.Date != d ) ).Select( d => ( d, (int?)null ) )
			];

			var booked = new List<string>();
			// A member is told only about their own other bookings, never another player's.
			var asked = byMember is { } self ? lines.Where( l => l.Member?.Id == self ).ToList() : lines;
			foreach ( var (when, id) in dates ) booked.AddRange( await BookedAsync( db, site, when, input, asked, id, dates.Count > 1, Ended( when, input.End, now ) ) );

			var guests = lines
				.Select( l => ( Line: l, NewlyWaived: l.FeeWaived && !( l.Member is not null && had.TryGetValue( l.Member.Id, out var was ) && was.GuestFeeWaived ) ) )
				.Where( x => x.Line.Member is null || x.NewlyWaived )
				.Select( x => new CheckGuest( LastFirst( x.Line.Name ), x.Line.Member is null, x.NewlyWaived ) )
				.ToList();

			if ( booked.Count > 0 || guests.Count > 0 || closing.Count > 0 || skipped.Count > 0 || payerChanges.Count > 0 )
			{
				return new Result( null, new Check(
					booked,
					guests,
					closing.Count > 0 ? BookingClose.Describe( closing ) : null,
					skipped.Count > 0 ? [ .. skipped.Select( BookingRepeat.Line ) ] : null,
					Payments: payerChanges.Count > 0 ? [ .. payerChanges.Select( c => c.Ask ) ] : null
				), null );
			}
		}

		var outbox = new BookingEmails.Outbox( db, email, site, now, bcc );
		await using var transaction = await db.Database.BeginTransactionAsync();
		var effects = type == BookingType.Closed ? await BookingClose.FindAsync( db, site.Id, date, input.Start, input.End, closedCourts, except ) : [];

		if ( type != BookingType.Closed && await ClashAsync( db, site, date, stretches, except, byMember is null ) is { } clash ) return Fail( clash, ClashField );
		if ( ballMachine && await MachineProblemAsync( db, site, date, input, except ) is { } machines ) return Fail( machines, null );

		var skips = await BookingRepeat.SkipsAsync( db, site, later, input.Start, input.End, stretches, [] );
		var courts = await db.Courts.Where( c => c.SiteId == site.Id && c.Active ).ToDictionaryAsync( c => c.Number );
		var booking = existing ?? new Booking { SiteId = site.Id, Date = date, CreatedBy = staff, CreatedAt = now, CreatedByMemberId = byMember };
		booking.Status = byMember is not null ? BookingStatus.Member
			: existing is null ? BookingStatus.Staff
			: existing.Status == BookingStatus.Member ? BookingStatus.Confirmed
			: existing.Status;
		var created = later.Where( d => skips.All( s => s.Date != d ) ).Select( d => new Booking { SiteId = site.Id, Date = d, CreatedBy = staff, CreatedAt = now } ).ToList();
		var added = new List<string>();
		var guestRows = new Dictionary<string, Member>( StringComparer.OrdinalIgnoreCase );

		if ( details.DropIn is not null && booking.Type != BookingType.Program )
		{
			db.BookingPlayers.RemoveRange( booking.Players );
			booking.Players.Clear();
		}

		try
		{
			var closing = effects.Count > 0 ? BookingClose.Describe( effects ) : null;
			if ( effects.Count > 0 ) outbox.Closure( effects, details.Reason! );
			if ( effects.Count > 0 )
			{
				foreach ( var split in await BookingClose.ApplyAsync( db, effects, staff, who, details.Reason!, now ) ) outbox.Saved( split.Id, null, BookingEmails.Take( split ), null );
			}

			if ( existing is not null )
			{
				// The old slots go first, so the unique slot index never sees the old and new rows of the same court at once.
				db.BookingSlots.RemoveRange( existing.Segments.SelectMany( s => s.Slots ) );
				db.BookingSegments.RemoveRange( existing.Segments );
				await db.SaveAuditStepAsync();

				existing.Segments.Clear();

				existing.UpdatedBy = staff;
				existing.UpdatedAt = now;
			}

			booking.Date = date;
			if ( moving && booking.Series is { } rule )
			{
				if ( date < rule.FirstDate ) rule.FirstDate = date;
				if ( date > rule.LastDate ) rule.LastDate = date;
			}
			await FillAsync( booking, true );
			foreach ( var row in created ) await FillAsync( row, false );

			var series = NewSeries();

			if ( existing is null ) db.Bookings.Add( booking );
			db.Bookings.AddRange( created );
			if ( audited is not null ) BookingAudits.AddChanged( db, audited, booking, who, now, auditReason );
			else db.BookingAudits.Add( BookingAudits.Created( [ booking, .. created ], who, now ) );

			await db.SaveChangesAsync();

			var by = byMember is { } self && members.TryGetValue( self, out var actor ) ? $"{actor.FirstName} {actor.LastName}" : null;
			outbox.Saved( booking.Id, emailed, BookingEmails.Take( booking ), by );
			await outbox.HoldAsync();
			await db.SaveChangesAsync();
			await transaction.CommitAsync();

			var done = Done( now, date, input, type, details, ballMachine, stretches, lines, added, closing, RepeatFacts( series ) );
			if ( movedFrom is not null ) done = done with { Facts = [ .. done.Facts, new Fact( "Moved From", [ movedFrom ] ) ] };
			done = WithPayerChanges( done, payerChanges );
			done = done with { Facts = [ .. done.Facts, .. outbox.Facts() ] };
			return new Result( null, null, WithPaymentDetails( done, booking ) );
		}
		catch ( DbUpdateException )
		{
			return Fail( $"Someone else just booked one of these courts. {ClashAfter}", ClashField );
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
			row.BringingGuest = input.BringingGuest;
			row.BallMachineFeeCents = ballMachine ? row.BallMachineFeeCents ?? site.BallMachineFeeCents ?? 0 : null;
			if ( !ballMachine || row.BallMachineFeeCents == 0 || lines.Any( l => !l.Guest ) ) row.BallMachinePaidBy = null;
			else if ( edited && input.MachinePayment is not null )
				row.BallMachinePaidBy = input.MachinePayment switch { "Cash" => PaymentMethod.Cash, "Credit" => PaymentMethod.Credit, _ => null };
			row.Notes = string.IsNullOrWhiteSpace( input.Notes ) ? null : input.Notes.Trim();

			foreach ( var (number, start, end) in CourtSpans( stretches ) )
			{
				var segment = new BookingSegment { Booking = row, Court = courts[ number ], Start = Time( start ), End = Time( end ) };
				segment.FillSlots( row.Date );
				row.Segments.Add( segment );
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

				if ( !line.Guest || type is BookingType.PrivateLesson or BookingType.BirthdayParty ) player.GuestFeeCents = 0;
				else if ( player.IsMember || player.Id == 0 || player.CourtRateId is null ) player.GuestFeeCents = site.GuestFeeCents ?? 0;
				player.IsMember = !line.Guest;
				player.GuestFeeWaived = line.FeeWaived;
				( player.PaidBy, player.PaidByMemberId ) = edited ? ( line.Paid, line.PayerId ) : BookingParts.Settle( player.PaidBy, player.PaidByMemberId, line.Guest, payers );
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
		async Task<Member> GuestRowAsync( string name ) => guestRows.TryGetValue( name, out var guest ) ? guest : guestRows[ name ] = await GuestAsync( db, name, added, now );

		BookingSeries? NewSeries()
		{
			if ( existing is not null || until is null ) return null;

			var series = new BookingSeries { SiteId = site.Id, Weekdays = repeat!.Weekdays, Frequency = repeat.Frequency, Interval = repeat.Interval, WeekOfMonth = repeat.WeekOfMonth, FirstDate = date, LastDate = later.Count > 0 ? later[ ^1 ] : date, CreatedBy = staff, CreatedAt = now };
			Rule( series );
			db.BookingSeries.Add( series );
			booking.Series = series;
			foreach ( var row in created ) row.Series = series;

			return series;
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

			return existing?.SeriesId is null ? [] : [ new( "Repeats", [ "Changed this date only. The rest of the series is unchanged." ] ) ];
		}
	}

	/// <summary>Edit This and All That Follow (RTC-18 decision 17): only Court Display and Desk Notes change, on this date and every later one in its series.</summary>
	private static async Task<Result> SaveFollowingAsync( RtcDbContext db, Booking booking, Input input, string staff, string account, DateTime now )
	{
		var program = booking.Type == BookingType.Program;
		var display = string.IsNullOrWhiteSpace( input.CourtDisplay ) ? null : input.CourtDisplay.Trim();
		if ( program && display?.Length > TextLimit ) return Fail( $"Keep the Court Display to {TextLimit} characters or fewer.", "display" );

		var notes = string.IsNullOrWhiteSpace( input.Notes ) ? null : input.Notes.Trim();
		var rows = await db.Bookings.Where( b => b.SeriesId == booking.SeriesId && b.Date >= booking.Date ).OrderBy( b => b.Date ).ToListAsync();
		var displays = new List<string?>();
		var noteChanges = new List<string?>();
		var changedRows = new List<Booking>();

		foreach ( var row in rows )
		{
			var showsDisplay = program && row.Type == BookingType.Program;
			if ( showsDisplay && row.CourtDisplay != display ) displays.Add( row.CourtDisplay );
			if ( row.Notes != notes ) noteChanges.Add( row.Notes );
			if ( ( showsDisplay && row.CourtDisplay != display ) || row.Notes != notes ) changedRows.Add( row );

			if ( showsDisplay ) row.CourtDisplay = display;
			row.Notes = notes;
			row.UpdatedBy = staff;
			row.UpdatedAt = now;
		}

		var changes = new List<Change>();
		if ( displays.Count > 0 ) changes.Add( new Change( "Court Display", null, Was( displays ), display ) );
		if ( noteChanges.Count > 0 ) changes.Add( new Change( "Desk Notes", null, Was( noteChanges ), notes ) );
		if ( changedRows.Count == 0 ) db.SkipAuditOnce();
		else db.BookingAudits.Add( BookingAudits.ChangedSeries( booking, changedRows[ ^1 ].Date, changedRows.Count, changes, account, now ) );

		await db.SaveChangesAsync();

		var following = rows.Count( r => r.Id != booking.Id );
		var rest = following switch { 0 => "", 1 => " and the one that follows", _ => $" and the {following} that follow" };
		var saved = Describe( booking, now );
		var repeats = new Fact( "Repeats", [ $"{BookingRepeat.Say( booking.Series! )}. Changed this date{rest}." ] );

		return new Result( null, null, saved with { Facts = [ .. saved.Facts.Select( f => f.Label == "Repeats" ? repeats : f ) ], Following = following } );

		static string? Was( List<string?> values ) => values.Distinct().Count() == 1 ? values[ 0 ] : "Various";
	}

	/// <summary>Deletes a booking with its segments, slots and players, freeing its courts, and writes its audit row; for a series date, also every later date, with one audit row for them all.</summary>
	/// <param name="admin">Admin: may delete a booking on any day; other staff within <see cref="BookingDialog.StaffPastDays"/>.</param>
	/// <param name="account">The staff member for the audit row, as <see cref="BookingAudits.Account"/> words it; null uses <paramref name="staff"/>.</param>
	/// <param name="reason">The delete confirm's Reason, or the closure's name; blank for none.</param>
	/// <param name="byClosure">Cancelled because a closure left it outside open hours.</param>
	/// <param name="email">Emails each Reservation player; null sends none.</param>
	/// <param name="by">The member cancelling their own reservation; null for staff.</param>
	public static async Task<Deleted> DeleteAsync( RtcDbContext db, Site site, int id, BookingRepeat.Scope scope, string staff, DateTime now, bool admin, string? account = null, string? reason = null, bool byClosure = false, EmailOutbox? email = null, string? by = null, string? bcc = null )
	{
		if ( reason?.Trim().Length > ReasonLimit ) return new Deleted( $"Keep the reason to {ReasonLimit} characters or fewer.", null );

		var booking = await BookingParts.WithParts( db ).SingleOrDefaultAsync( b => b.Id == id && b.SiteId == site.Id );
		if ( booking is null ) return new Deleted( "This booking was already deleted. The schedule shows what's booked now.", null );
		if ( !BookingDialog.CanChange( booking.Date, now, admin ) ) return new Deleted( PastLimit( "delete a booking on" ), null );

		List<Booking> rows = [ booking ];
		var following = booking.SeriesId is not null && scope == BookingRepeat.Scope.Following;

		if ( following )
		{
			var seriesId = booking.SeriesId!.Value;
			rows.AddRange( await BookingParts.WithParts( db ).Where( b => b.SeriesId == seriesId && b.Id != booking.Id && b.Date >= booking.Date ).OrderBy( b => b.Date ).ToListAsync() );

			var rule = await db.BookingSeries.SingleAsync( s => s.Id == seriesId );
			var last = booking.Date.AddDays( -1 );
			if ( last >= rule.FirstDate && last < rule.LastDate ) rule.LastDate = last;
		}

		var who = account ?? staff;
		db.BookingAudits.Add( following ? BookingAudits.DeletedSeries( rows, who, now, reason ) : BookingAudits.Deleted( booking, who, now, reason, byClosure ) );

		var others = rows.Count - 1;
		var more = others switch { 0 => "", 1 => ", and 1 later date in the series", _ => $", and {others} later dates in the series" };
		var message = $"Deleted: {Say( booking )}, {Long( booking.Date )}{more}.";

		var outbox = email is null ? null : new BookingEmails.Outbox( db, email, site, now, bcc );
		if ( outbox is not null ) foreach ( var row in rows ) outbox.Deleted( row, reason, byClosure, by );

		// The holds are read and written under one write lock, so the outbox can't release one between.
		await using var transaction = db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync() : null;
		await BookingAudits.RemoveAsync( db, rows );
		if ( outbox is not null ) await outbox.HoldAsync();
		await db.SaveChangesAsync();
		if ( transaction is not null ) await transaction.CommitAsync();

		return new Deleted( null, message );
	}

	/// <returns>"Reservation", "Hanson Group", "Quickstart": the type or its name.</returns>
	public static string Title( Booking booking ) => booking.Type switch
	{
		BookingType.Pct => booking.PctGroup?.Name ?? PctGroup.DefaultLabel,
		BookingType.Program => ProgramTitle( booking.ProgramName, booking.ProgramLevel ) ?? TypeName( booking.Type ),
		_ => TypeName( booking.Type )
	};

	/// <returns>"Reservation, Court 4, 4pm-5pm", "Hanson Group, Courts 5 and 6, 6pm-8pm": the type or its name, the courts it starts on and its whole time.</returns>
	public static string Say( Booking booking )
	{
		var title = Title( booking );
		var first = booking.Segments.Where( s => s.Start == booking.Start ).Select( s => s.Court.Number ).Distinct().Order().ToList();

		return $"{title}, {( first.Count == 0 ? "no court" : CourtsSay( first ) )}, {Range( Minutes( booking.Start ), Minutes( booking.End ) )}";
	}

	/// <returns>A booking worded as Booking Saved words it, for a sign-in that may only look at it.</returns>
	public static Saved Describe( Booking booking, DateTime now )
	{
		var stretches = StretchesOf( booking.Segments.Select( s => ( s.Court.Number, Minutes( s.Start ), Minutes( s.End ) ) ) );

		var lines = booking.Players.Where( p => p.CourtRate is not null || booking.Type == BookingType.PrivateLesson )
			.OrderBy( p => p.Sort )
			.Select( p => new Line( p.Member, p.Name, p.CourtRate!, p.RateCents, !p.IsMember, p.GuestFeeWaived, p.PaidBy, p.PaidByMemberId, BookingParts.Payer( booking, p ) ) )
			.ToList();

		var input = new Input( "", Minutes( booking.Start ), Minutes( booking.End ), null, [], [], booking.BallMachine, null, null, null, null, booking.Notes, false, BringingGuest: booking.BringingGuest );
		var details = new Detail( null, booking.PctGroup, booking.ProgramName, booking.Instructor, booking.Reason, booking.ProgramSchedule, booking.ProgramLevel, booking.CourtDisplay, ProgramSpecial: booking.ProgramSpecial );
		List<Fact> repeat = booking.Series is { } series ? [ new( "Repeats", [ BookingRepeat.Say( series ) ] ) ] : [];

		return WithPaymentDetails( Done( now, booking.Date, input, booking.Type, details, booking.BallMachine, stretches, lines, [], null, repeat ), booking );
	}

	private static Saved WithPaymentDetails( Saved saved, Booking booking )
	{
		if ( booking.Type == BookingType.Program && booking.Players.Count > 0 )
			return saved with { Facts = [ .. saved.Facts, new Fact( "Who Showed Up", [ .. booking.Players.OrderBy( p => p.Sort ).Select( p => BookingParts.Player( booking, p ) ) ] ) ] };
		var fee = booking.MachineCharge( null );
		if ( fee == 0 ) return saved;
		var paid = booking.BallMachinePaidBy is { } by ? $"paid by {by}" : "unpaid";
		return saved with { Facts = [ .. saved.Facts, new Fact( "Ball Machine Payment", [ $"{ProgramCost.Money( fee )}, {paid}" ] ) ] };
	}

	/// <summary>Record Who Showed Up: replaces one drop-in class date's names. Staff may on the class day and the day after, Admin on any day.</summary>
	/// <param name="account">The staff member for an audit row, as <see cref="BookingAudits.Account"/> words it.</param>
	public static async Task<Result> RecordNamesAsync( RtcDbContext db, Site site, AttendanceInput input, string staff, string account, DateTime now, bool admin, EmailOutbox? email = null )
	{
		await using var transaction = await db.Database.BeginTransactionAsync();
		var booking = await BookingParts.WithParts( db ).Include( b => b.SiteProgram ).SingleOrDefaultAsync( b => b.Id == input.BookingId && b.SiteId == site.Id );
		if ( booking is not { IsDropIn: true } ) return Fail( "This class doesn't record who showed up. Close the dialog to see the schedule now.", null );
		if ( !BookingDialog.CanRecord( booking.Date, now, admin ) ) return Fail( booking.Date > DateOnly.FromDateTime( now ) ? "Who showed up can only be recorded once the class day comes." : PastLimit( "record who showed up on" ), null );

		var before = BookingAudits.Take( booking );
		var emailed = BookingEmails.Take( booking );
		var had = booking.Players.ToList();
		if ( await ApplyAttendanceAsync( db, booking, booking.SiteProgram!, input.Players, [], input.Confirmed, now ) is { } issue ) return issue;

		BookingAudits.AddAttendance( db, before, had, booking, account, now );
		booking.UpdatedAt = now;
		booking.UpdatedBy = staff;
		await db.SaveChangesAsync();

		if ( email is not null )
		{
			var outbox = new BookingEmails.Outbox( db, email, site, now );
			outbox.Attendance( booking.Id, emailed, BookingEmails.Take( booking ) );
			await outbox.HoldAsync();
			await db.SaveChangesAsync();
		}
		await transaction.CommitAsync();

		return new Result( null, null, Describe( booking, now ) );
	}

	private static async Task<Result?> ApplyAttendanceAsync( RtcDbContext db, Booking booking, SiteProgram program, IReadOnlyList<PlayerInput> inputs, List<string> added, bool confirmed, DateTime now )
	{
		if ( program.PriceCents is not { } price || !string.Equals( program.PriceUnit, "Visit", StringComparison.OrdinalIgnoreCase ) )
			return Fail( "Set the program's Price per Visit before recording attendance.", "program" );
		if ( inputs.Any( p => p.PaidBy is not null && BookingParts.Method( p.PaidBy ) is null ) )
			return Fail( "Choose how the attendee paid, or leave them unpaid.", "players" );
		var ids = inputs.Select( p => p.MemberId ).OfType<int>().Distinct().ToList();
		var members = await db.Members.Include( m => m.Memberships ).Where( m => ids.Contains( m.Id ) && m.MergedIntoMemberId == null ).ToDictionaryAsync( m => m.Id );
		if ( ids.Count != members.Count ) return Fail( "An attendee is no longer on the member list. Pick them again.", "players" );
		var names = inputs.Where( p => p.MemberId is null ).Select( p => TitleCase( p.Name ) ).Distinct().ToList();
		if ( names.Any( name => !name.Contains( ' ' ) ) ) return Fail( "Type a first and last name for each new guest.", "players" );
		var count = ids.Count + names.Count;
		var full = program.MaxDropIns is { } cap && count > cap && count > booking.Players.Count ? $"{count} of {cap} spots filled" : null;
		if ( !confirmed && ( names.Count > 0 || full is not null ) ) return new Result( null, new Check( [], [ .. names.Select( name => new CheckGuest( LastFirst( name ), true, false ) ) ], Full: full ), null );
		var guests = new Dictionary<string, Member>();
		foreach ( var name in names ) guests.Add( name, await GuestAsync( db, name, added, now ) );

		var original = booking.Players.ToList();
		var byMember = original.ToDictionary( p => p.Member );
		var kept = new HashSet<Member>();
		var payments = new List<(BookingPlayer Player, PlayerInput Input)>();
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
			payments.Add( ( attendee, input ) );
		}
		foreach ( var gone in original.Where( p => !kept.Contains( p.Member ) ) )
		{
			booking.Players.Remove( gone );
			db.BookingPlayers.Remove( gone );
		}

		foreach ( var (player, input) in payments )
			( player.PaidBy, player.PaidByMemberId ) = BookingParts.Settle( BookingParts.Method( input.PaidBy ), null, !player.IsMember, new HashSet<int>() );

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
	public static string? ProgramTitle( string? name, string? level ) => name is null ? null : level is null || SameName( level, name ) ? name : $"{name} - {level}";

	private static bool SameName( string? part, string name ) => string.Equals( part?.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase );

	/// <returns>"Instructional Leagues - Evenings - 3.5", with a special day's label last.</returns>
	public static string? ProgramFull( string? name, string? schedule, string? level, string? special ) =>
		name is null ? null : string.Join( " - ", new[] { name, schedule, SameName( level, name ) ? null : level, special }.Where( p => p is not null ) );

	/// <returns>Reservation and Private Lesson take players and Birthday Party its hosts; the other types don't (RTC-04).</returns>
	private static bool TakesPlayers( BookingType type ) => type is BookingType.Reservation or BookingType.PrivateLesson or BookingType.BirthdayParty;

	private static Detail Details( BookingType type, Input input )
	{
		(string? Value, string? Field, string? Label) text = type switch
		{
			BookingType.Program => ( input.ProgramName, "program", "Class or Program" ),
			BookingType.PrivateLesson or BookingType.BirthdayParty => ( input.Instructor, "instructor", "Instructor" ),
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
			BookingType.PrivateLesson or BookingType.BirthdayParty => new Detail( null, Instructor: value ),
			BookingType.Closed when value is null => new Detail( new Problem( "Type why the court is closed, e.g. Net repair.", "reason" ) ),
			BookingType.Closed => new Detail( null, Reason: value ),
			_ => new Detail( null )
		};

		static string? Trimmed( string? text ) => string.IsNullOrWhiteSpace( text ) ? null : text.Trim();
	}

	/// <returns>Why an ended booking can't take the sent program, group or instructor; null when it keeps them.</returns>
	private static string? LockedChange( Booking existing, BookingType type, Input input, Detail details )
	{
		static string? Blank( string? text ) => string.IsNullOrWhiteSpace( text ) ? null : text.Trim();

		return type switch
		{
			BookingType.Program when details.ProgramId != existing.SiteProgramId || details.EventId != existing.EventId
				|| ( details.ProgramId is not null && ( details.ScheduleKey != existing.ProgramScheduleKey || details.LevelKey != existing.ProgramLevelKey || details.SpecialKey != existing.ProgramSpecialKey ) )
				|| ( details.ProgramId is null && details.EventId is null && details.ProgramName != existing.ProgramName )
				=> "A class or program that's already over keeps its program.",
			BookingType.Pct when input.GroupId != existing.PctGroupId => "A PCT booking that's already over keeps its group.",
			BookingType.PrivateLesson or BookingType.BirthdayParty when Blank( input.Instructor ) != Blank( existing.Instructor ) => "A booking that's already over keeps its instructor.",
			_ => null
		};
	}

	/// <returns>Why the times or courts can't be booked as sent, before anything is read but the day; null when they can.</returns>
	private static Problem? Shape( Input input, CourtDay day, BookingType type, bool staff )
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
			if ( segments.Count > 1 && !MultiCourtMoves( type, staff ) && segments[ k ].Courts.Distinct().Count() > 1 ) return new Problem( $"Several courts at once must be free the whole time: choose one court for {Range( start, end )}.", "courts" );
			if ( segments[ k ].Courts.FirstOrDefault( c => !day.Courts.Contains( c ) ) is var missing and > 0 ) return new Problem( $"Court {missing} can't be booked. Choose courts again.", "courts" );
		}

		return null;
	}

	/// <returns>Whether each move may hold several courts, so a court can join or leave partway through: staff bookings other than Closed.</returns>
	public static bool MultiCourtMoves( BookingType type, bool staff ) => staff && type != BookingType.Closed;

	/// <returns>Each court's continuous times, joining one court's back-to-back stretches.</returns>
	internal static List<(int Court, int Start, int End)> CourtSpans( IEnumerable<Stretch> stretches )
	{
		var spans = new List<(int Court, int Start, int End)>();
		foreach ( var (court, start, end) in stretches.SelectMany( s => s.Courts.Select( c => ( Court: c, s.Start, s.End ) ) ).OrderBy( x => x.Court ).ThenBy( x => x.Start ) )
		{
			if ( spans.Count > 0 && spans[ ^1 ].Court == court && spans[ ^1 ].End == start ) spans[ ^1 ] = spans[ ^1 ] with { End = end };
			else spans.Add( ( court, start, end ) );
		}
		return spans;
	}

	/// <returns>Courts held over time as back-to-back stretches: a new one wherever the set of courts changes.</returns>
	internal static List<Stretch> StretchesOf( IEnumerable<(int Court, int Start, int End)> spans )
	{
		var list = spans.ToList();
		var cuts = list.SelectMany( s => new[] { s.Start, s.End } ).Distinct().Order().ToList();
		var stretches = new List<Stretch>();
		foreach ( var (from, to) in cuts.Zip( cuts.Skip( 1 ) ) )
		{
			var courts = list.Where( s => s.Start <= from && s.End >= to ).Select( s => s.Court ).Distinct().Order().ToList();
			if ( courts.Count == 0 ) continue;
			if ( stretches.Count > 0 && stretches[ ^1 ].End == from && stretches[ ^1 ].Courts.SequenceEqual( courts ) ) stretches[ ^1 ] = stretches[ ^1 ] with { End = to };
			else stretches.Add( new Stretch( from, to, courts ) );
		}
		return stretches;
	}

	private static List<Stretch> Stretches( Input input ) => [ .. input.Segments.Select( ( s, k ) => new Stretch(
		s.Start,
		k + 1 < input.Segments.Count ? input.Segments[ k + 1 ].Start : input.End,
		[ .. s.Courts.Distinct().Order() ]
	) ) ];

	/// <returns>The refusal for staff who aren't Admin on a day past <see cref="BookingDialog.StaffPastDays"/>; <paramref name="what"/> finishes "Only an Admin can".</returns>
	internal static string PastLimit( string what ) => $"Only an Admin can {what} a day more than {BookingDialog.StaffPastDays} days ago.";

	/// <returns>Each picked player on another booking that overlaps, at either site: never a block, only a question (RTC-04).</returns>
	/// <param name="except">The booking being edited, whose own players don't count.</param>
	/// <param name="sayDate">Several dates are checked (a series), so each line names its date.</param>
	/// <param name="past">The booking has ended, so the lines say "was already booked".</param>
	private static async Task<IReadOnlyList<string>> BookedAsync( RtcDbContext db, Site site, DateOnly date, Input input, List<Line> lines, int? except, bool sayDate, bool past )
	{
		var on = sayDate ? $" on {Long( date )}" : "";
		var ids = lines.Where( l => l.Member is not null ).Select( l => l.Member!.Id ).ToList();
		if ( ids.Count == 0 ) return [];

		var start = Time( input.Start );
		var end = Time( input.End );

		var rows = await db.BookingPlayers.AsNoTracking()
			.Where( p => ids.Contains( p.MemberId ) && p.BookingId != except && p.Booking.Date == date && !p.Booking.MovedInside && p.Booking.Start < end && p.Booking.End > start )
			.Select( p => new { p.MemberId, p.Booking.Start, p.Booking.End, p.Booking.SiteId, Site = p.Booking.Site.Name, Courts = p.Booking.Segments.Select( s => s.Court.Number ).ToList() } )
			.ToListAsync();

		return [ .. lines
			.Where( l => l.Member is not null )
			.SelectMany( l => rows.Where( r => r.MemberId == l.Member!.Id ).Take( 1 ).Select( r =>
				$"{l.Name} {( past ? "was" : "is" )} already booked {Range( Minutes( r.Start ), Minutes( r.End ) )} on {( r.SiteId == site.Id ? "" : $"the {r.Site} " )}{CourtsSay( [ .. r.Courts.Distinct().Order() ] )}{on}. Book them here too?" ) ) ];
	}

	/// <returns>The first chosen court another booking holds, naming that booking; null when every court is free.</returns>
	private static async Task<string?> ClashAsync( RtcDbContext db, Site site, DateOnly date, List<Stretch> stretches, int? except, bool staff ) =>
		ClashText( await StaffBookings.ListAsync( db, site.Id, date, except ), stretches, staff ) is { } clash ? $"{clash}. {ClashAfter}" : null;

	/// <summary>The problem field for a court taken meanwhile: the dialog reloads its day and clears the courts.</summary>
	public const string ClashField = "clash";
	private const string ClashAfter = "The schedule now shows what's free; choose the courts again.";

	/// <returns>"Court 5 is already booked 4pm-5pm: Reservation (Pat Quinlan)" for the first chosen court one of <paramref name="items"/> holds; null when none does.</returns>
	/// <param name="staff">Names what holds it; a member is told only the court and time.</param>
	public static string? ClashText( IReadOnlyList<CourtSchedule.Item> items, IReadOnlyList<Stretch> stretches, bool staff = true )
	{
		foreach ( var stretch in stretches )
		{
			foreach ( var court in stretch.Courts )
			{
				var hit = items.FirstOrDefault( i => i.Court == court && Minutes( i.Start ) < stretch.End && Minutes( i.End ) > stretch.Start );
				if ( hit is null ) continue;

				var booked = $"Court {court} is already booked {Range( Minutes( hit.Start ), Minutes( hit.End ) )}";
				return staff ? $"{booked}: {hit.Title}{( hit.Who is null ? "" : $" ({hit.Who})" )}" : booked;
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

	private static async Task<Member> GuestAsync( RtcDbContext db, string name, List<string> added, DateTime now )
	{
		var space = name.LastIndexOf( ' ' );
		var first = name[ ..space ];
		var last = name[ ( space + 1 ).. ];

		var existing = await db.Members.FirstOrDefaultAsync( m => m.MergedIntoMemberId == null
			&& !m.Memberships.Any()
			&& m.FirstName.ToLower() == first.ToLower() && m.LastName.ToLower() == last.ToLower() );
		if ( existing is not null ) return existing;

		var guest = new Member { FirstName = first, LastName = last, CreatedAt = now };
		db.Members.Add( guest );
		added.Add( LastFirst( name ) );

		return guest;
	}

	/// <returns>The booking's day is past, or it's today and its end time has passed.</returns>
	public static bool Ended( DateOnly date, int endMinute, DateTime now ) => date < DateOnly.FromDateTime( now ) || date == DateOnly.FromDateTime( now ) && endMinute <= Minutes( TimeOnly.FromDateTime( now ) );

	/// <returns>"Reservation", "Permanent Court Time", "Class / Program", "Private Lesson", "Closed".</returns>
	public static string TypeName( BookingType type ) => type switch
	{
		BookingType.Pct => "Permanent Court Time",
		BookingType.Program => "Class / Program",
		BookingType.PrivateLesson => "Private Lesson",
		BookingType.BirthdayParty => "Birthday Party",
		BookingType.Closed => "Closing",
		_ => "Reservation"
	};

	/// <param name="repeat">The Repeats line, and a new series' skipped dates.</param>
	private static Saved Done( DateTime now, DateOnly date, Input input, BookingType type, Detail details, bool ballMachine, List<Stretch> stretches, List<Line> lines, List<string> added, BookingClose.Closing? closing, IReadOnlyList<Fact> repeat )
	{
		var when = $"{Long( date )}, from {Clock( input.Start )} to {Clock( input.End )}";
		var first = stretches[ 0 ];
		var verb = type == BookingType.Closed ? "closed" : "booked";
		var past = Ended( date, input.End, now );
		var noCaller = past || type != BookingType.Reservation;

		var lead = stretches.Count == 1
			? $"{CourtsSay( first.Courts )} {( first.Courts.Count == 1 ? ( past ? "was" : "is" ) : ( past ? "were" : "are" ) )} {verb} {when}."
			: $"{char.ToUpperInvariant( verb[ 0 ] )}{verb[ 1.. ]} {when}, changing courts:";

		var facts = new List<Fact>();
		if ( noCaller )
		{
			facts.Add( new Fact( "Date", [ Long( date ) ] ) );
			facts.Add( new Fact( "Time", [ Range( input.Start, input.End ) ] ) );
			facts.Add( stretches.Count == 1 ? new Fact( first.Courts.Count == 1 ? "Court" : "Courts", [ CourtsSay( first.Courts ) ] ) : new Fact( "Courts", [ .. stretches.Select( s => $"{Range( s.Start, s.End )}: {CourtsSay( s.Courts )}" ) ] ) );
		}
		facts.Add( new Fact( "Type", [ TypeName( type ) ] ) );

		switch ( type )
		{
			case BookingType.Pct: facts.Add( new Fact( "Group", [ BookingParts.GroupName( details.Group ) ] ) ); break;
			case BookingType.Program:
				facts.Add( new Fact( "Program", [ ProgramFull( details.ProgramName, details.ProgramSchedule, details.ProgramLevel, details.ProgramSpecial )! ] ) );
				if ( details.CourtDisplay is not null ) facts.Add( new Fact( "Court Display", [ details.CourtDisplay ] ) );
				break;
			case BookingType.PrivateLesson or BookingType.BirthdayParty: facts.Add( new Fact( "Instructor", [ details.Instructor ?? "None" ] ) ); break;
			case BookingType.Closed when details.Reason is not null: facts.Add( new Fact( "Reason", [ details.Reason ] ) ); break;
		}

		var noun = type == BookingType.BirthdayParty ? "Host" : "Player";
		if ( lines.Count > 0 ) facts.Add( new Fact( lines.Count == 1 ? noun : $"{noun}s", [ .. lines.Select( RateLine ) ] ) );
		if ( added.Count > 0 ) facts.Add( new Fact( "Guests Added", [ $"{string.Join( "; ", added )} (found by name next time)" ] ) );
		if ( type == BookingType.Reservation ) facts.Add( new Fact( "Ball Machine", [ ballMachine ? "Yes" : "No" ] ) );
		if ( input.BringingGuest ) facts.Add( new Fact( "Guests", [ "Bringing guests, who check in and pay at the desk beforehand" ] ) );

		facts.AddRange( repeat );

		if ( !string.IsNullOrWhiteSpace( input.Notes ) ) facts.Add( new Fact( "Desk Notes", [ input.Notes.Trim() ] ) );
		if ( closing is not null ) facts.AddRange( BookingClose.Facts( closing ) );

		return new Saved(
			lead,
			stretches.Count == 1 || noCaller ? [] : [ .. stretches.Select( s => $"At {Clock( s.Start )}, use {CourtsSay( s.Courts )}" ) ],
			facts,
			NoCaller: noCaller
		);

		string RateLine( Line l )
		{
			var said = BookingParts.PaidSay( l.Paid?.ToString(), l.Payer );
			if ( l.Rate is null ) return $"{l.Name}: Private Lesson, {Money( (int)Math.Round( (decimal)l.Cents / lines.Count ) )}, {said ?? "not paid"}";
			var custom = l.Rate.Kind == CourtRateKind.Custom ? $", {Money( l.Cents )} per hour" : "";
			var fee = !l.Guest || type == BookingType.BirthdayParty ? "" : l.FeeWaived ? ", Guest Fee waived" : ", with Guest Fee";
			var paid = said is not null ? $", {said}" : l.Rate.Kind == CourtRateKind.NoCharge && type == BookingType.Reservation ? "" : ", not paid";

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
