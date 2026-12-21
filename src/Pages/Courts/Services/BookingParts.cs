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

	/// <returns>"Pat Quinlan (guest): Custom $15.50/hr, Guest Fee waived, paid Cash".</returns>
	internal static string Player( Booking booking, BookingPlayer p )
	{
		if ( booking.Type == BookingType.PrivateLesson && p.CourtRateId is null )
			return $"{p.Name}: Private Lesson, {ProgramCost.Money( (int)Math.Round( (decimal)p.RateCents / booking.Players.Count ) )}{( p.PaidBy is { } methodPaid ? $", paid {methodPaid}" : ", not paid" )}";
		if ( p.CourtRate is null ) return $"{p.Name}{( p.IsMember ? "" : " (guest)" )}: {ProgramCost.Money( p.RateCents )} per visit{( p.PaidBy is { } by ? $", paid {by}" : p.RateCents == 0 ? "" : ", not paid" )}";
		var custom = p.CourtRate.Kind == CourtRateKind.Custom ? $" {( p.RateCents / 100m ).ToString( p.RateCents % 100 == 0 ? "$0" : "$0.00", CultureInfo.InvariantCulture )}/hr" : "";
		var fee = p.IsMember || booking.Type == BookingType.BirthdayParty ? "" : p.GuestFeeWaived ? ", Guest Fee waived" : ", with Guest Fee";
		var paid = p.PaidBy is { } method ? $", paid {method}" : p.CourtRate.Kind == CourtRateKind.NoCharge && booking.Type == BookingType.Reservation ? "" : ", not paid";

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
