using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Courts;

/// <summary>A booking's edit history in <see cref="ContentHistory"/>: what staff saw before and after each add, change, Paid or delete, worded for a later report (RTC-04, RTC-11). Nothing reads it back yet.</summary>
public static class BookingHistory
{
	public const string TableName = "Booking";

	public const string PageTitle = "Court Availability";

	/// <summary>Loads a booking with everything <see cref="Snapshot"/> reads, tracked for a save.</summary>
	public static IQueryable<Booking> WithParts( RtcDbContext db ) => db.Bookings
		.Include( b => b.Series )
		.Include( b => b.PctGroup )
		.Include( b => b.Segments ).ThenInclude( s => s.Court )
		.Include( b => b.Segments ).ThenInclude( s => s.Slots )
		.Include( b => b.Players ).ThenInclude( p => p.CourtRate )
		.Include( b => b.Players ).ThenInclude( p => p.Member )
		.AsSplitQuery();

	/// <returns>The booking as staff read it, by label: Time, Courts, Type, the type's field, Players, Ball Machine and Desk Notes; empty parts are left out.</returns>
	public static Dictionary<string, string> Snapshot( Booking booking )
	{
		var values = new Dictionary<string, string>
		{
			[ "Time" ] = OpenTimes.Range( Minutes( booking.Start ), Minutes( booking.End ) ),
			[ "Courts" ] = Courts( booking ),
			[ "Type" ] = BookingSave.TypeName( booking.Type )
		};

		Put( values, "Group", booking.Type == BookingType.Pct ? GroupName( booking.PctGroup ) : null );
		Put( values, "Program", BookingSave.ProgramFull( booking.ProgramName, booking.ProgramSchedule, booking.ProgramLevel, booking.ProgramSpecial ) );
		Put( values, "Court Display", booking.CourtDisplay );
		Put( values, "Instructor", booking.Instructor );
		Put( values, "Reason", booking.Reason );
		Put( values, booking.Type == BookingType.Program ? "Who Showed Up" : "Players", string.Join( "; ", booking.Players.OrderBy( p => p.Sort ).Select( p => Player( booking, p ) ) ) );
		Put( values, "Ball Machine", booking.BallMachine ? "Yes" : null );
		Put( values, "Ball Machine Payment", booking.BallMachinePaidBy?.ToString() );
		Put( values, "Desk Notes", booking.Notes );

		return values;
	}

	/// <summary>Adds the history row for <paramref name="booking"/>, saved with it, or nothing when a change changed nothing staff can see.</summary>
	/// <param name="before">Null for a new booking.</param>
	/// <param name="after">Null for a delete.</param>
	public static void Add( RtcDbContext db, Booking booking, HistoryAction action, Dictionary<string, string>? before, Dictionary<string, string>? after, string by, DateTime at )
	{
		before ??= [];
		after ??= [];

		var keys = action == HistoryAction.Modified
			? before.Keys.Union( after.Keys ).Where( k => before.GetValueOrDefault( k ) != after.GetValueOrDefault( k ) ).ToList()
			: [ .. before.Keys.Union( after.Keys ) ];

		if ( keys.Count == 0 ) return;

		db.ContentHistory.Add( new ContentHistory
		{
			TableName = TableName,
			RowId = booking.Id,
			SiteId = booking.SiteId,
			PageTitle = PageTitle,
			ItemName = $"{BookingSave.TypeName( booking.Type )}, {booking.Date.ToString( "dddd, MMMM d, yyyy", CultureInfo.InvariantCulture )}",
			Action = action,
			BeforeJson = JsonSerializer.Serialize( keys.Where( before.ContainsKey ).ToDictionary( k => k, k => before[ k ] ) ),
			AfterJson = JsonSerializer.Serialize( keys.Where( after.ContainsKey ).ToDictionary( k => k, k => after[ k ] ) ),
			ChangedBy = by,
			ChangedAt = at
		} );
	}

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
		var fee = p.IsMember ? "" : p.GuestFeeWaived ? ", Guest Fee waived" : ", with Guest Fee";
		var paid = p.PaidBy is { } method ? $", paid {method}" : ", not paid";

		return $"{p.Name}{( p.IsMember ? "" : " (guest)" )}: {p.CourtRate.Name}{custom}{fee}{paid}";
	}

	/// <returns>A PCT booking's group as staff know it: its name, or "No Group".</returns>
	public static string GroupName( PctGroup? group ) => group?.Name ?? "No Group";

	private static void Put( Dictionary<string, string> values, string label, string? value )
	{
		if ( !string.IsNullOrWhiteSpace( value ) ) values[ label ] = value;
	}

	private static int Minutes( TimeOnly time ) => time.Hour * 60 + time.Minute;
}
