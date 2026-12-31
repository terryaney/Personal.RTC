using System.Globalization;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Courts;

/// <summary>How staff read a booking: its courts, its players and the parts to load for them.</summary>
public static class BookingParts
{
	/// <summary>Loads a booking with everything the text below reads, tracked for a save.</summary>
	public static IQueryable<Booking> WithParts( RtcDbContext db ) => db.Bookings
		.Include( b => b.Series )
		.Include( b => b.PctGroup )
		.Include( b => b.Segments ).ThenInclude( s => s.Court )
		.Include( b => b.Segments ).ThenInclude( s => s.Slots )
		.Include( b => b.Players ).ThenInclude( p => p.CourtRate )
		.Include( b => b.Players ).ThenInclude( p => p.Member )
		.AsSplitQuery();

	/// <returns>"Court 4", "Courts 5, 6", or "Court 4 4pm-4:30pm → Court 3 4:30pm-5pm" for a booking that moves.</returns>
	internal static string Courts( Booking booking )
	{
		var stretches = booking.Segments
			.GroupBy( s => ( s.Start, s.End ) )
			.OrderBy( g => g.Key.Start )
			.Select( g => ( g.Key.Start, g.Key.End, Numbers: g.Select( s => s.Court.Number ).Order().ToList() ) )
			.ToList();

		static string Say( List<int> numbers ) => numbers.Count == 1 ? $"Court {numbers[ 0 ]}" : $"Courts {string.Join( ", ", numbers )}";

		return stretches.Count == 1
			? Say( stretches[ 0 ].Numbers )
			: string.Join( " → ", stretches.Select( s => $"{Say( s.Numbers )} {OpenTimes.Range( Minutes( s.Start ), Minutes( s.End ) )}" ) );
	}

	public static PaymentMethod? Method( string? paidBy ) => paidBy switch
	{
		nameof( PaymentMethod.Cash ) => PaymentMethod.Cash,
		nameof( PaymentMethod.Credit ) => PaymentMethod.Credit,
		nameof( PaymentMethod.Charge ) => PaymentMethod.Charge,
		_ => null
	};

	/// <summary>Only a guest is paid for, and only by a member on the same booking. Without that member a Charge is unpaid, while Cash and Credit stay collected.</summary>
	/// <param name="payers">The booking's members, by id.</param>
	public static (PaymentMethod? Method, int? PayerId) Settle( PaymentMethod? method, int? payerId, bool guest, IReadOnlySet<int> payers )
	{
		var payer = guest && method is not null && payerId is { } id && payers.Contains( id ) ? payerId : null;
		return ( method == PaymentMethod.Charge && payer is null ? null : method, payer );
	}

	/// <returns>The name, as booked, of the member who paid for this guest; null when they paid themselves.</returns>
	public static string? Payer( Booking booking, BookingPlayer player ) => player.PaidByMemberId is not { } id ? null
		: booking.Players.FirstOrDefault( p => ( p.Member?.Id ?? p.MemberId ) == id )?.Name;

	/// <returns>"Cash", "Cash by Pat Quinlan" or "Charge to Pat Quinlan"; null when not paid.</returns>
	public static string? PaidText( PaymentMethod? method, string? payer ) =>
		method is null || payer is null ? method?.ToString() : method == PaymentMethod.Charge ? $"Charge to {payer}" : $"{method} by {payer}";

	/// <returns>"paid Cash", "paid Cash by Pat Quinlan" or "charged to Pat Quinlan"; null when not paid.</returns>
	public static string? PaidSay( string? method, string? payer ) => method is null ? null
		: method == nameof( PaymentMethod.Charge ) ? $"charged to {payer}"
		: payer is null ? $"paid {method}" : $"paid {method} by {payer}";

	/// <returns>"Pat Quinlan (guest): Custom $15.50/hr, Guest Fee waived, paid Cash".</returns>
	internal static string Player( Booking booking, BookingPlayer p )
	{
		var said = PaidSay( p.PaidBy?.ToString(), Payer( booking, p ) );
		if ( booking.Type == BookingType.PrivateLesson && p.CourtRateId is null )
			return $"{p.Name}: Private Lesson, {ProgramCost.Money( (int)Math.Round( (decimal)p.RateCents / booking.Players.Count ) )}, {said ?? "not paid"}";
		if ( p.CourtRate is null ) return $"{p.Name}{( p.IsMember ? "" : " (guest)" )}: {ProgramCost.Money( p.RateCents )} per visit{( said is not null ? $", {said}" : p.RateCents == 0 ? "" : ", not paid" )}";
		var custom = p.CourtRate.Kind == CourtRateKind.Custom ? $" {( p.RateCents / 100m ).ToString( p.RateCents % 100 == 0 ? "$0" : "$0.00", CultureInfo.InvariantCulture )}/hr" : "";
		var fee = p.IsMember || booking.Type == BookingType.BirthdayParty ? "" : p.GuestFeeWaived ? ", Guest Fee waived" : ", with Guest Fee";
		var paid = said is not null ? $", {said}" : p.CourtRate.Kind == CourtRateKind.NoCharge && booking.Type == BookingType.Reservation ? "" : ", not paid";

		return $"{p.Name}{( p.IsMember ? "" : " (guest)" )}: {p.CourtRate.Name}{custom}{fee}{paid}";
	}

	/// <returns>The Bookings CSV's Group / Program / Instructor: a PCT group, a class's full name or a lesson's instructor; null for other types.</returns>
	public static string? Detail( Booking booking ) => booking.Type switch
	{
		BookingType.Pct => GroupName( booking.PctGroup ),
		BookingType.Program => BookingSave.ProgramFull( booking.ProgramName, booking.ProgramSchedule, booking.ProgramLevel, booking.ProgramSpecial ),
		BookingType.PrivateLesson or BookingType.BirthdayParty => booking.Instructor,
		_ => null
	};

	/// <returns>A PCT booking's group as staff know it: its name, or "No Group".</returns>
	public static string GroupName( PctGroup? group ) => group?.Name ?? "No Group";

	private static int Minutes( TimeOnly time ) => time.Hour * 60 + time.Minute;
}
