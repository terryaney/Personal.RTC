using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Courts;

/// <summary>Hard deletes bookings and words their <see cref="BookingAudit"/> rows: one per save, one per series action, one per drop-in added or removed.</summary>
public static class BookingAudits
{
	/// <param name="RateId">Null for a Private Lesson or a drop-in visit.</param>
	/// <param name="Price">"Court Time $24/hr", "Private Lesson $80" or "Per visit $18".</param>
	public sealed record PlayerCharge( int MemberId, string Name, bool Guest, bool FeeWaived, int GuestFeeCents, int? RateId, string? RateName, bool Custom, int Cents, string Price, PaymentMethod? Paid );

	/// <summary>What a booking charges, taken before an edit to compare with after it.</summary>
	/// <param name="MachineCents">What the ball machine charges: 0 when a member is on the booking.</param>
	/// <param name="Times">"5:00-6:30pm".</param>
	/// <param name="CourtMinutes">Every segment's minutes added up: two courts for an hour is 120.</param>
	public sealed record Charges( IReadOnlyList<PlayerCharge> Players, bool BallMachine, int MachineCents, PaymentMethod? MachinePaidBy, string Times, int Minutes, string Courts, int CourtMinutes );

	/// <param name="Key">The member's id, or the typed name of a guest not saved yet.</param>
	/// <param name="GuestFee">"$10" or "Waived" for a guest on a Reservation; null otherwise.</param>
	public sealed record PlayerState( string Key, string Name, string Rate, string? GuestFee, string? Paid );

	/// <summary>A booking as a reader of the audit sees it, taken before a change to compare with after it.</summary>
	/// <param name="Fields">Each of <see cref="FieldOrder"/> that has a value.</param>
	public sealed record Snapshot( IReadOnlyDictionary<string, string> Fields, IReadOnlyList<PlayerState> Players, Charges Charges );

	public static readonly IReadOnlyList<string> FieldOrder =
		[ "Date", "Time", "Courts", "Type", "Group", "Program", "Court Display", "Instructor", "Reason", "Ball Machine", "Ball Machine Paid", "Desk Notes", "Status" ];

	/// <summary>The fields a row's own columns already show, left out of a Created row's details.</summary>
	private static readonly HashSet<string> InColumns = [ "Date", "Time", "Courts", "Type", "Group", "Program", "Instructor" ];

	private static readonly HashSet<string> MoveFields = [ "Date", "Time", "Courts" ];

	/// <returns>"Pat Quinlan (pat@example.com)".</returns>
	public static string Account( ClaimsPrincipal user ) => $"{user.FindFirstValue( ClaimTypes.Name )} ({user.FindFirstValue( ClaimTypes.Email )})";

	/// <summary>Removes <paramref name="rows"/> (loaded with <see cref="BookingParts.WithParts"/>, so their segments, slots and players go too) and each series left with no bookings. Takes effect at the next save.</summary>
	public static async Task RemoveAsync( RtcDbContext db, IReadOnlyList<Booking> rows )
	{
		db.Bookings.RemoveRange( rows );
		var ids = rows.Select( r => r.Id ).ToList();

		foreach ( var seriesId in rows.Select( r => r.SeriesId ).OfType<int>().Distinct() )
		{
			if ( await db.Bookings.AnyAsync( b => b.SeriesId == seriesId && !ids.Contains( b.Id ) ) ) continue;
			if ( await db.BookingSeries.FindAsync( seriesId ) is { } series ) db.BookingSeries.Remove( series );
		}
	}

	/// <summary>Needs the booking's segments with their courts, its players with their rates, and its PCT group.</summary>
	public static Snapshot Take( Booking booking )
	{
		var fields = new Dictionary<string, string>();
		void Set( string field, string? value )
		{
			if ( !string.IsNullOrWhiteSpace( value ) ) fields[ field ] = value;
		}

		Set( "Date", booking.Date.ToString( "ddd, MMM d, yyyy", CultureInfo.InvariantCulture ) );
		Set( "Time", OpenTimes.Range( MinutesOf( booking.Start ), MinutesOf( booking.End ) ) );
		Set( "Courts", booking.Segments.Count == 0 ? null : BookingParts.Courts( booking ) );
		Set( "Type", BookingSave.TypeName( booking.Type ) );
		if ( booking.Type == BookingType.Pct ) Set( "Group", BookingParts.GroupName( booking.PctGroup ) );
		if ( booking.Type == BookingType.Program )
		{
			Set( "Program", BookingSave.ProgramFull( booking.ProgramName, booking.ProgramSchedule, booking.ProgramLevel, booking.ProgramSpecial ) );
			Set( "Court Display", booking.CourtDisplay );
		}
		if ( booking.Type is BookingType.PrivateLesson or BookingType.BirthdayParty ) Set( "Instructor", booking.Instructor );
		if ( booking.Type == BookingType.Closed ) Set( "Reason", booking.Reason );
		if ( booking.Type == BookingType.Reservation ) Set( "Ball Machine", booking.BallMachine ? "Yes" : "No" );
		if ( booking.MachineCharge( null ) > 0 ) Set( "Ball Machine Paid", booking.BallMachinePaidBy?.ToString() ?? "Not paid" );
		Set( "Desk Notes", booking.Notes );
		Set( "Status", booking.Status switch
		{
			BookingStatus.Member => "Made online, not confirmed",
			BookingStatus.Confirmed => "Confirmed by staff",
			_ => "Made by staff"
		} );

		var players = booking.Players.OrderBy( p => p.Sort ).Select( p => new PlayerState(
			KeyOf( p ),
			p.Name,
			Price( booking, p ),
			booking.Type == BookingType.Reservation && !p.IsMember ? p.GuestFeeWaived ? "Waived" : Money( p.GuestFeeCents ) : null,
			BookingParts.PaidText( p.PaidBy, BookingParts.Payer( booking, p ) ) ) ).ToList();

		return new Snapshot( fields, players, ChargesOf( booking ) );
	}

	/// <returns>Each field and player value that differs, in <see cref="FieldOrder"/> then player order; empty when nothing a reader would see changed.</returns>
	public static List<Change> Compare( Snapshot before, Snapshot after )
	{
		var changes = new List<Change>();

		foreach ( var field in FieldOrder )
		{
			var was = before.Fields.GetValueOrDefault( field );
			var now = after.Fields.GetValueOrDefault( field );
			if ( was != now ) changes.Add( new Change( field, null, was, now ) );
		}

		var kept = after.Players.ToDictionary( p => p.Key );
		foreach ( var was in before.Players )
		{
			if ( !kept.TryGetValue( was.Key, out var now ) )
			{
				changes.Add( new Change( "Player", was.Name, was.Rate, null ) );
				continue;
			}

			if ( was.Rate != now.Rate ) changes.Add( new Change( "Rate", was.Name, was.Rate, now.Rate ) );
			if ( was.GuestFee != now.GuestFee ) changes.Add( new Change( "Guest Fee", was.Name, was.GuestFee, now.GuestFee ) );
			if ( was.Paid != now.Paid ) changes.Add( new Change( "Paid", was.Name, was.Paid, now.Paid ) );
		}

		var had = before.Players.Select( p => p.Key ).ToHashSet();
		changes.AddRange( after.Players.Where( p => !had.Contains( p.Key ) ).Select( p => new Change( "Player", p.Name, null, p.Rate ) ) );

		return changes;
	}

	/// <summary>Adds the Changed or Moved row for what changed since <paramref name="before"/>; when nothing a reader would see changed, the next save needs no row.</summary>
	/// <param name="reason">The closure's name when a closure shortened the booking or took its courts; why a member left.</param>
	public static void AddChanged( RtcDbContext db, Snapshot before, Booking booking, string account, DateTime now, string? reason = null, bool byClosure = false )
	{
		if ( Changed( before, booking, account, now, reason, byClosure ) is { } row ) db.BookingAudits.Add( row );
		else db.SkipAuditOnce();
	}

	/// <returns>A Moved row when only the date, time or courts changed, a Changed row otherwise; null when nothing changed.</returns>
	public static BookingAudit? Changed( Snapshot before, Booking booking, string account, DateTime now, string? reason = null, bool byClosure = false )
	{
		var changes = Compare( before, Take( booking ) );
		if ( changes.Count == 0 ) return null;

		var reductions = Reductions( before.Charges, booking );
		var moved = changes.All( c => c.Player is null && MoveFields.Contains( c.Field ) );
		var row = Row( booking, moved ? BookingAuditAction.Moved : BookingAuditAction.Changed, account, now, reason, byClosure, Courts( [ booking ] ), new ChangedDetails( changes, reductions ) );
		row.ReducesCharge = reductions.Count > 0;

		return row;
	}

	/// <summary>One Changed row for Edit This and All That Follow.</summary>
	/// <param name="booking">The date the edit started from.</param>
	/// <param name="through">The last date changed.</param>
	/// <param name="count">How many dates changed.</param>
	public static BookingAudit ChangedSeries( Booking booking, DateOnly through, int count, IReadOnlyList<Change> changes, string account, DateTime now )
	{
		var row = Row( booking, BookingAuditAction.Changed, account, now, null, false, Courts( [ booking ] ), new ChangedDetails( changes, [], count ) );
		if ( through > booking.Date ) row.ThroughDate = through;

		return row;
	}

	/// <summary>One Created row for a new booking, or for every date of a new series.</summary>
	/// <param name="rows">The booking first; a series' other dates after it. Not saved yet is fine.</param>
	/// <param name="reason">The closure's name when a closure split the booking off another.</param>
	public static BookingAudit Created( IReadOnlyList<Booking> rows, string account, DateTime now, string? reason = null, bool byClosure = false )
	{
		var first = rows[ 0 ];
		var last = rows.Max( r => r.Date );
		var fields = Take( first ).Fields.Where( f => !InColumns.Contains( f.Key ) ).Select( f => new Change( f.Key, null, null, f.Value ) ).ToList();
		var players = first.Players.OrderBy( p => p.Sort ).Select( p => AuditOf( first, p, RateType( first, p ) ) ).ToList();

		var row = Row( first, BookingAuditAction.Created, account, now, reason, byClosure, Courts( rows ), new CreatedDetails( rows.Count, players, fields ) );
		if ( last > first.Date ) row.ThroughDate = last;

		return row;
	}

	/// <summary>Record Who Showed Up: a DropInAdded or DropInRemoved row per name, and one Changed row for Paid on the names kept; when nothing changed, the next save needs no row.</summary>
	/// <param name="had">The players before the change.</param>
	public static void AddAttendance( RtcDbContext db, Snapshot before, IReadOnlyList<BookingPlayer> had, Booking booking, string account, DateTime now )
	{
		var rows = new List<BookingAudit>();
		rows.AddRange( had.Where( p => !booking.Players.Contains( p ) ).Select( p => DropIn( booking, p, false, false, account, now ) ) );
		rows.AddRange( booking.Players.Where( p => !had.Contains( p ) ).Select( p => DropIn( booking, p, true, false, account, now ) ) );

		var paid = Compare( before, Take( booking ) ).Where( c => c.Field != "Player" ).ToList();
		if ( paid.Count > 0 )
		{
			var reductions = Reductions( before.Charges, booking ).Where( r => r.Kind != ReductionKind.PlayerRemoved ).ToList();
			var row = Row( booking, BookingAuditAction.Changed, account, now, null, false, Courts( [ booking ] ), new ChangedDetails( paid, reductions ) );
			row.ReducesCharge = reductions.Count > 0;
			rows.Add( row );
		}

		if ( rows.Count == 0 ) db.SkipAuditOnce();
		else db.BookingAudits.AddRange( rows );
	}

	/// <summary>A DropInAdded or DropInRemoved row for one player on a drop-in class.</summary>
	/// <param name="online">The member did it themselves.</param>
	public static BookingAudit DropIn( Booking booking, BookingPlayer player, bool added, bool online, string account, DateTime now, string? reason = null )
	{
		var row = Row( booking, added ? BookingAuditAction.DropInAdded : BookingAuditAction.DropInRemoved, account, now, reason, false, Courts( [ booking ] ),
			new DropInDetails( AuditOf( booking, player, Price( booking, player ) ), online ) );
		row.ReducesCharge = !added && player.RateCents > 0;

		return row;
	}

	/// <summary>A Deleted row for one booking: its players with Member or Guest, rate type and Paid, and its ball machine.</summary>
	public static BookingAudit Deleted( Booking booking, string account, DateTime now, string? reason, bool byClosure ) =>
		Row( booking, BookingAuditAction.Deleted, account, now, reason, byClosure, Courts( [ booking ] ), new DeletedBookingDetails(
			[ .. booking.Players.OrderBy( p => p.Sort ).Select( p => AuditOf( booking, p, RateType( booking, p ) ) ) ],
			booking.BallMachine ? 1 : 0,
			booking.BallMachine && booking.MachineCharge( null ) > 0 ? booking.BallMachinePaidBy?.ToString() : null ) );

	/// <summary>One Deleted row for a series delete: the count, date range, the distinct players with Member or Guest and the ball machines. No fees: they can be recalculated.</summary>
	/// <param name="rows">By date; the first is the date the delete started from.</param>
	public static BookingAudit DeletedSeries( IReadOnlyList<Booking> rows, string account, DateTime now, string? reason )
	{
		var first = rows[ 0 ];
		var last = rows.Max( r => r.Date );
		var players = rows.SelectMany( r => r.Players.OrderBy( p => p.Sort ) ).DistinctBy( p => p.MemberId ).Select( p => new AuditPlayer( p.Name, MemberOrGuest( p ) ) ).ToList();

		var audit = Row( first, BookingAuditAction.Deleted, account, now, reason, false, Courts( rows ),
			new DeletedSeriesDetails( rows.Count, first.Date, last, players, rows.Count( r => r.BallMachine ) ) );
		audit.ThroughDate = last;

		return audit;
	}

	public static Charges ChargesOf( Booking booking ) => new(
		[ .. booking.Players.Select( p => new PlayerCharge(
			p.Member?.Id ?? p.MemberId,
			p.Name,
			!p.IsMember,
			p.GuestFeeWaived,
			p.GuestFeeCents,
			p.CourtRate?.Id ?? p.CourtRateId,
			p.CourtRate?.Name,
			p.CourtRate?.Kind == CourtRateKind.Custom,
			p.RateCents,
			Price( booking, p ),
			p.PaidBy ) ) ],
		booking.BallMachine,
		booking.MachineCharge( null ),
		booking.BallMachinePaidBy,
		OpenTimes.Range( MinutesOf( booking.Start ), MinutesOf( booking.Start ) + Length( booking.Start, booking.End ) ),
		Length( booking.Start, booking.End ),
		Courts( [ booking ] ),
		booking.Segments.Sum( s => Length( s.Start, s.End ) ) );

	/// <returns>Each way the charge went down from <paramref name="before"/> to <paramref name="booking"/>; empty when nothing was lowered. Adding players or raising a charge lowers nothing.</returns>
	public static List<Reduction> Reductions( Charges before, Booking booking )
	{
		var after = ChargesOf( booking );
		var reductions = new List<Reduction>();

		if ( after.Minutes < before.Minutes ) reductions.Add( new Reduction( ReductionKind.Shortened, null, before.Times, after.Times ) );
		if ( after.Minutes > 0 && before.Minutes > 0 && after.CourtMinutes * before.Minutes < before.CourtMinutes * after.Minutes )
			reductions.Add( new Reduction( ReductionKind.CourtDropped, null, before.Courts, after.Courts ) );

		foreach ( var was in before.Players )
		{
			var kept = after.Players.FirstOrDefault( p => p.MemberId == was.MemberId );
			if ( kept is null )
			{
				reductions.Add( new Reduction( ReductionKind.PlayerRemoved, was.Name, was.Price, null ) );
				continue;
			}

			if ( kept.Guest && kept.FeeWaived && !was.FeeWaived ) reductions.Add( new Reduction( ReductionKind.FeeWaived, was.Name, Money( kept.GuestFeeCents ), Money( 0 ) ) );

			if ( kept.RateId is not null && was.RateId is not null && kept.Cents < was.Cents )
			{
				var kind = kept.Custom ? was.Custom ? ReductionKind.OverrideLowered : ReductionKind.OverrideAdded
					: kept.RateId != was.RateId ? ReductionKind.RateCheaper : (ReductionKind?)null;
				if ( kind is { } lowered ) reductions.Add( new Reduction( lowered, was.Name, was.Price, kept.Price ) );
			}
		}

		if ( before.BallMachine && !after.BallMachine ) reductions.Add( new Reduction( ReductionKind.BallMachineRemoved, null, Money( before.MachineCents ), null ) );

		return reductions;
	}

	/// <returns>What deleting past bookings loses: each Paid, ball machine payment and drop-in name, e.g. "Pat Quinlan paid Cash"; empty when nothing is recorded.</returns>
	/// <param name="sayDate">Several dates, so each line starts with its date.</param>
	public static IReadOnlyList<string> Loses( IEnumerable<Booking> rows, bool sayDate )
	{
		var lines = new List<string>();

		foreach ( var booking in rows.OrderBy( b => b.Date ) )
		{
			var on = sayDate ? $"{booking.Date.ToString( "dddd, MMMM d", CultureInfo.InvariantCulture )}: " : "";
			var players = booking.Players.OrderBy( p => p.Sort ).ToList();

			if ( booking.Type == BookingType.Program && players.Count > 0 )
				lines.Add( $"{on}Drop-in names: {string.Join( ", ", players.Select( p => BookingParts.PaidSay( p.PaidBy?.ToString(), BookingParts.Payer( booking, p ) ) is { } said ? $"{p.Name} ({said})" : p.Name ) )}" );
			else
				lines.AddRange( players.Where( p => p.PaidBy is not null ).Select( p => $"{on}{p.Name} {BookingParts.PaidSay( p.PaidBy.ToString(), BookingParts.Payer( booking, p ) )}" ) );

			if ( booking.BallMachine && booking.BallMachinePaidBy is { } machine ) lines.Add( $"{on}Ball machine payment ({machine})" );
		}

		return lines;
	}

	private static BookingAudit Row( Booking booking, BookingAuditAction action, string account, DateTime now, string? reason, bool byClosure, string courts, BookingAuditDetails details ) => new()
	{
		SiteId = booking.SiteId,
		BookingId = booking.Id == 0 ? null : booking.Id,
		SeriesId = booking.SeriesId,
		Subject = booking,
		Action = action,
		ByClosure = byClosure,
		ActionAt = now,
		Account = account,
		Reason = string.IsNullOrWhiteSpace( reason ) ? null : reason.Trim(),
		Date = booking.Date,
		Start = booking.Start,
		End = booking.End,
		Courts = courts,
		Type = BookingSave.TypeName( booking.Type ),
		GroupProgramInstructor = BookingParts.Detail( booking ),
		Details = details
	};

	/// <returns>"3, 4": every court the bookings hold.</returns>
	private static string Courts( IEnumerable<Booking> rows ) =>
		string.Join( ", ", rows.SelectMany( r => r.Segments ).Select( s => s.Court.Number ).Distinct().Order() );

	private static string KeyOf( BookingPlayer player ) =>
		( player.Member?.Id ?? player.MemberId ) is var id and > 0 ? id.ToString( CultureInfo.InvariantCulture ) : $"new:{player.Name}";

	/// <returns>"Court Time $24/hr", "Private Lesson $80" or "Per visit $18".</returns>
	private static string Price( Booking booking, BookingPlayer player ) =>
		player.CourtRate is { } rate ? $"{rate.Name} {Hourly( player.RateCents )}" : $"{RateType( booking, player )} {Money( player.RateCents )}";

	private static AuditPlayer AuditOf( Booking booking, BookingPlayer player, string rateType ) =>
		new( player.Name, MemberOrGuest( player ), rateType, player.PaidBy?.ToString(), BookingParts.Payer( booking, player ) );

	private static string MemberOrGuest( BookingPlayer player ) => player.IsMember ? "Member" : "Guest";

	private static string RateType( Booking booking, BookingPlayer player ) =>
		booking.Type == BookingType.PrivateLesson ? "Private Lesson" : player.CourtRate?.Name ?? "Per visit";

	private static int MinutesOf( TimeOnly time ) => time.Hour * 60 + time.Minute;

	private static int Length( TimeOnly start, TimeOnly end ) => (int)( end - start ).TotalMinutes;

	private static string Hourly( int cents ) => $"{Money( cents )}/hr";

	private static string Money( int cents ) => ( cents / 100m ).ToString( cents % 100 == 0 ? "$0" : "$0.00", CultureInfo.InvariantCulture );
}
