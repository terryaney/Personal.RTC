using System.Globalization;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Courts;

/// <summary>Hard deletes bookings and writes their <see cref="BookingAudit"/> rows: one per booking deleted, one per series delete, one per save that lowers a charge.</summary>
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

	/// <summary>A Deleted row for one booking: its players with Member or Guest, rate type and Paid, and its ball machine.</summary>
	public static BookingAudit Deleted( Booking booking, string account, DateTime now, string? reason, bool byClosure ) =>
		Row( booking, BookingAuditAction.Deleted, account, now, reason, byClosure, Courts( [ booking ] ), new DeletedBookingDetails(
			[ .. booking.Players.OrderBy( p => p.Sort ).Select( p => new AuditPlayer( p.Name, MemberOrGuest( p ), RateType( booking, p ), p.PaidBy?.ToString() ) ) ],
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
			p.CourtRate is { } rate ? $"{rate.Name} {Hourly( p.RateCents )}" : $"{RateType( booking, p )} {Money( p.RateCents )}",
			p.PaidBy ) ) ],
		booking.BallMachine,
		booking.MachineCharge( null ),
		booking.BallMachinePaidBy,
		OpenTimes.Range( MinutesOf( booking.Start ), MinutesOf( booking.Start ) + Length( booking.Start, booking.End ) ),
		Length( booking.Start, booking.End ),
		Courts( [ booking ] ),
		booking.Segments.Sum( s => Length( s.Start, s.End ) ) );

	/// <returns>A ChargeReduced row listing each reduction from <paramref name="before"/> to <paramref name="booking"/>; null when nothing was lowered. Adding players or raising a charge lowers nothing.</returns>
	/// <param name="reason">The closure's name when a closure shortened the booking or took its courts.</param>
	public static BookingAudit? ChargeReduced( Charges before, Booking booking, string account, DateTime now, string? reason = null, bool byClosure = false )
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

			if ( was.Paid is { } paid && kept.Paid is null ) reductions.Add( new Reduction( ReductionKind.PaidUnchecked, was.Name, paid.ToString(), null ) );
		}

		if ( before.BallMachine && !after.BallMachine ) reductions.Add( new Reduction( ReductionKind.BallMachineRemoved, null, Money( before.MachineCents ), null ) );
		else if ( before.MachinePaidBy is { } machinePaid && after.MachinePaidBy is null && after.MachineCents > 0 )
			reductions.Add( new Reduction( ReductionKind.PaidUnchecked, null, machinePaid.ToString(), null ) );

		return reductions.Count == 0 ? null : Row( booking, BookingAuditAction.ChargeReduced, account, now, reason, byClosure, Courts( [ booking ] ), new ChargeReducedDetails( reductions ) );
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
				lines.Add( $"{on}Drop-in names: {string.Join( ", ", players.Select( p => p.PaidBy is { } by ? $"{p.Name} (paid {by})" : p.Name ) )}" );
			else
				lines.AddRange( players.Where( p => p.PaidBy is not null ).Select( p => $"{on}{p.Name} paid {p.PaidBy}" ) );

			if ( booking.BallMachine && booking.BallMachinePaidBy is { } machine ) lines.Add( $"{on}Ball machine payment ({machine})" );
		}

		return lines;
	}

	private static BookingAudit Row( Booking booking, BookingAuditAction action, string account, DateTime now, string? reason, bool byClosure, string courts, BookingAuditDetails details ) => new()
	{
		SiteId = booking.SiteId,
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

	private static string MemberOrGuest( BookingPlayer player ) => player.IsMember ? "Member" : "Guest";

	private static string RateType( Booking booking, BookingPlayer player ) =>
		booking.Type == BookingType.PrivateLesson ? "Private Lesson" : player.CourtRate?.Name ?? "Per visit";

	private static int MinutesOf( TimeOnly time ) => time.Hour * 60 + time.Minute;

	private static int Length( TimeOnly start, TimeOnly end ) => (int)( end - start ).TotalMinutes;

	private static string Hourly( int cents ) => $"{Money( cents )}/hr";

	private static string Money( int cents ) => ( cents / 100m ).ToString( cents % 100 == 0 ? "$0" : "$0.00", CultureInfo.InvariantCulture );
}
