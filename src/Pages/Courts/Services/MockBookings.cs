using System.Globalization;

namespace Rtc.Web.Pages.Courts;

/// <summary>A typical week of bookings until reservations exist (RTC-04, deleted in Phase 4): Indoor from Terry's sheets, Outdoor a summer guess.</summary>
public static class MockBookings
{
	private const string Reservation = "Reservation";
	private const string Pct = "Permanent Court Time";
	private const string Lesson = "Private Lesson";

	private sealed record Mock( TimeOnly Start, TimeOnly End, string Label, int[] Courts );

	private static readonly Mock[] IndoorWeekday =
	[
		B( "8:00", "9:30", Pct, 4, 5 ),
		B( "9:00", "11:00", "Senior Doubles", 1, 2, 3 ),
		B( "9:30", "11:00", Reservation, 6 ),
		B( "11:00", "12:30", Reservation, 4 ),
		B( "12:00", "14:00", Lesson, 6 ),
		B( "13:00", "14:00", Lesson, 1 ),
		B( "15:00", "18:00", Lesson, 6 ),
		B( "16:00", "17:30", "Junior Development", 1, 2, 3 ),
		B( "16:00", "17:00", "Quickstart", 4 ),
		B( "17:30", "19:30", "Advanced Player Development", 3, 4 ),
		B( "17:30", "19:00", "Junior Development", 1, 2 ),
		B( "18:00", "19:30", Reservation, 5 ),
		B( "18:00", "20:00", Lesson, 6 ),
		B( "19:00", "20:30", Pct, 1, 2 ),
		B( "19:30", "21:00", Pct, 3, 4 ),
		B( "20:00", "21:00", "Boot Camp", 5, 6 )
	];

	private static readonly Mock[] IndoorSaturday =
	[
		B( "8:00", "10:00", "Junior Development", 1, 2, 3, 4 ),
		B( "8:00", "12:00", Lesson, 5 ),
		B( "9:00", "13:00", Lesson, 6 ),
		B( "10:00", "11:00", "Quickstart", 1, 2 ),
		B( "10:00", "12:00", "Advanced Player Development", 3, 4 ),
		B( "11:00", "12:30", Reservation, 1 ),
		B( "12:00", "13:30", Reservation, 2 ),
		B( "12:30", "14:00", Reservation, 3 ),
		B( "15:30", "17:00", "Saturday Afternoon Live", 1, 2, 3, 4 ),
		B( "15:30", "17:00", Reservation, 5 ),
		B( "16:00", "18:00", Lesson, 6 ),
		B( "17:00", "18:30", Reservation, 1, 2 ),
		B( "18:30", "20:00", Pct, 3, 4 )
	];

	private static readonly Mock[] IndoorSunday =
	[
		B( "8:00", "9:30", Reservation, 1, 2 ),
		B( "8:00", "11:00", Lesson, 6 ),
		B( "9:00", "10:30", "Boot Camp", 3, 4 ),
		B( "10:00", "11:30", Reservation, 1 ),
		B( "11:00", "12:30", Reservation, 5 ),
		B( "12:00", "15:30", "USTA League", 1, 2, 3, 4 ),
		B( "15:30", "17:00", Reservation, 5 ),
		B( "16:00", "17:30", Reservation, 6 ),
		B( "17:00", "18:30", Pct, 1, 2, 3 ),
		B( "18:30", "20:00", Reservation, 2 )
	];

	private static readonly Mock[] OutdoorDay =
	[
		B( "8:00", "9:30", Reservation, 7 ),
		B( "8:30", "12:00", "Junior Development", 1, 2, 3, 4 ),
		B( "9:00", "10:00", "Quickstart", 5, 6 ),
		B( "10:00", "11:30", Reservation, 8, 9 ),
		B( "13:00", "15:00", Lesson, 14 ),
		B( "17:00", "18:30", Reservation, 10 ),
		B( "18:00", "20:30", "USTA League", 1, 2, 3, 4, 5, 6 ),
		B( "18:00", "19:00", "Cardio-Tennis", 11, 12 )
	];

	/// <returns>The date's weekday template, one row per court; not yet cut to the day's hours.</returns>
	public static IEnumerable<CourtDay.Booking> For( string siteCode, DateOnly date )
	{
		var day = siteCode == "outdoor" ? OutdoorDay
			: date.DayOfWeek switch
			{
				DayOfWeek.Saturday => IndoorSaturday,
				DayOfWeek.Sunday => IndoorSunday,
				_ => IndoorWeekday
			};

		return day.SelectMany( m => m.Courts.Select( court => new CourtDay.Booking( court, m.Start, m.End, m.Label ) ) );
	}

	private static Mock B( string start, string end, string label, params int[] courts ) =>
		new( TimeOnly.Parse( start, CultureInfo.InvariantCulture ), TimeOnly.Parse( end, CultureInfo.InvariantCulture ), label, courts );
}
