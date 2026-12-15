using System.Globalization;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Courts;

/// <summary>Series (RTC-04 "Series"): the rule in <see cref="BookingSeries"/>, one <see cref="Booking"/> row per date, the dates a series can't take, and how a series reads.</summary>
public static class BookingRepeat
{
	/// <summary>What a change or delete on a series date covers.</summary>
	public enum Scope { One, Following }

	/// <param name="Why">"closed", "Court 5 is already booked 4pm-5pm: Reservation (Pat Quinlan)".</param>
	public sealed record Skip( DateOnly Date, string Why );

	/// <returns>Reservation and Closed bookings never repeat (RTC-04).</returns>
	public static bool Repeats( BookingType type ) => type is BookingType.Pct or BookingType.Program or BookingType.PrivateLesson;

	/// <returns>The last date a series from <paramref name="date"/> may run to: the last date of the site's season covering it (Terry, 2026-11-30); <paramref name="date"/> itself with no season.</returns>
	public static async Task<DateOnly> MaxUntilAsync( RtcDbContext db, int siteId, DateOnly date ) => await db.SiteSeasons.AsNoTracking()
		.Where( s => s.SiteId == siteId && s.FirstDate <= date && s.LastDate >= date )
		.OrderByDescending( s => s.FirstDate )
		.Select( s => (DateOnly?)s.LastDate )
		.FirstOrDefaultAsync() ?? date;

	/// <returns>Following for "following"; One for anything else.</returns>
	public static Scope ParseScope( string? scope ) => string.Equals( scope, "following", StringComparison.OrdinalIgnoreCase ) ? Scope.Following : Scope.One;

	/// <returns>"Dec 22, Dec 29".</returns>
	public static string Dates( IEnumerable<DateOnly> dates ) => string.Join( ", ", dates.Order().Select( d => d.ToString( "MMM d", CultureInfo.InvariantCulture ) ) );

	/// <returns>The last date the series actually runs: a delete from a date ends it the day before, not on a series date.</returns>
	public static DateOnly LastRun( BookingSeries series )
	{
		var dates = Later( series, series.FirstDate, series.LastDate );

		return dates.Count > 0 ? dates[ ^1 ] : series.FirstDate;
	}

	/// <returns>The rule for Repeat's "weekly" (or none given) or "monthly" from <paramref name="first"/>; null for anything else.</returns>
	public static BookingSeries? Rule( string? repeat, DateOnly first ) => repeat switch
	{
		null or "" or "weekly" => new BookingSeries { Weekdays = BookingDialog.DayFlag( first ), CreatedBy = "" },
		"monthly" => new BookingSeries { Weekdays = BookingDialog.DayFlag( first ), Frequency = RepeatFrequency.Monthly, WeekOfMonth = WeekOfMonth( first ), CreatedBy = "" },
		_ => null
	};

	/// <returns>1 for the first Monday of its month through 4, -1 for a fifth.</returns>
	public static int WeekOfMonth( DateOnly date ) => ( date.Day - 1 ) / 7 + 1 is var week and < 5 ? week : -1;

	/// <returns>The dates of <paramref name="rule"/> after <paramref name="first"/>, through <paramref name="until"/>.</returns>
	public static List<DateOnly> Later( BookingSeries rule, DateOnly first, DateOnly until )
	{
		var interval = Math.Max( 1, rule.Interval );
		var days = rule.Weekdays == RateDays.None ? BookingDialog.DayFlag( first ) : rule.Weekdays;
		var dates = new List<DateOnly>();

		if ( rule.Frequency == RepeatFrequency.Weekly )
		{
			var monday = first.AddDays( -( ( (int)first.DayOfWeek + 6 ) % 7 ) );

			for ( var date = first.AddDays( 1 ); date <= until; date = date.AddDays( 1 ) )
			{
				if ( days.HasFlag( BookingDialog.DayFlag( date ) ) && ( date.DayNumber - monday.DayNumber ) / 7 % interval == 0 ) dates.Add( date );
			}

			return dates;
		}

		var month = new DateOnly( first.Year, first.Month, 1 );

		for ( var k = 0; month.AddMonths( k ) <= until; k += interval )
		{
			if ( InMonth( rule, days, first, month.AddMonths( k ) ) is { } date && date > first && date <= until ) dates.Add( date );
		}

		return dates;
	}

	/// <returns>"Every Wednesday, until May 12", "First Monday of every month, until May 3", with the year when it isn't the first date's.</returns>
	public static string Say( BookingSeries series )
	{
		var days = Enumerable.Range( 0, 7 )
			.Select( i => series.FirstDate.AddDays( i ) )
			.Where( d => series.Weekdays.HasFlag( BookingDialog.DayFlag( d ) ) )
			.Select( d => d.DayOfWeek.ToString() )
			.ToList();
		var day = days.Count == 0 ? series.FirstDate.DayOfWeek.ToString() : And( days );

		var last = LastRun( series );
		var until = last.ToString( last.Year == series.FirstDate.Year ? "MMMM d" : "MMMM d, yyyy", CultureInfo.InvariantCulture );
		var months = series.Interval > 1 ? $"every {series.Interval} months" : "every month";

		var rule = series switch
		{
			{ Frequency: RepeatFrequency.Monthly, WeekOfMonth: { } week } => $"{Ordinal( week )} {day} of {months}",
			{ Frequency: RepeatFrequency.Monthly } => $"The {Nth( series.FirstDate.Day )} of {months}",
			{ Interval: > 1 } => $"Every {series.Interval} weeks on {day}",
			_ => $"Every {day}"
		};

		return $"{rule}, until {until}";
	}

	/// <returns>"Wednesday, December 23: closed".</returns>
	public static string Line( Skip skip ) => $"{skip.Date.ToString( "dddd, MMMM d", CultureInfo.InvariantCulture )}: {skip.Why}";

	/// <summary>The dates of <paramref name="dates"/> a booking can't take at its time and courts: the site closed or not open the whole time, a court no longer in use, or a court another booking holds.</summary>
	/// <param name="start">Minutes after midnight.</param>
	/// <param name="except">The bookings being rewritten, whose courts count as free.</param>
	public static async Task<IReadOnlyList<Skip>> SkipsAsync( RtcDbContext db, Site site, IReadOnlyList<DateOnly> dates, int start, int end, IReadOnlyList<BookingSave.Stretch> stretches, IReadOnlyCollection<int> except )
	{
		if ( dates.Count == 0 ) return [];

		var hours = await SiteHours.LoadAsync( db, dates.Min(), dates.Max() );
		var active = await db.Courts.AsNoTracking().Where( c => c.SiteId == site.Id && c.Active ).Select( c => c.Number ).ToListAsync();
		var wanted = stretches.SelectMany( s => s.Courts ).Distinct().ToList();
		var from = Time( start );
		var to = Time( end );

		var taken = await db.BookingSegments.AsNoTracking()
			.Where( s => s.Booking.SiteId == site.Id && dates.Contains( s.Booking.Date ) && !s.Booking.MovedInside
				&& !except.Contains( s.BookingId ) && wanted.Contains( s.Court.Number ) && s.Start < to && s.End > from )
			.Select( s => s.Booking.Date )
			.Distinct()
			.ToListAsync();

		var skips = new List<Skip>();

		foreach ( var date in dates )
		{
			if ( NotOpen( hours.For( site.Id, date ), start, end ) is { } why )
			{
				skips.Add( new Skip( date, why ) );
				continue;
			}

			if ( wanted.FirstOrDefault( c => !active.Contains( c ) ) is var gone and > 0 )
			{
				skips.Add( new Skip( date, $"Court {gone} isn't in use" ) );
				continue;
			}

			if ( !taken.Contains( date ) ) continue;

			var items = ( await StaffBookings.ListAsync( db, site.Id, date ) ).Where( i => !except.Contains( i.BookingId ) ).ToList();
			var clash = BookingSave.ClashText( items, stretches );
			if ( clash is not null ) skips.Add( new Skip( date, clash ) );
		}

		return skips;
	}

	/// <returns>"closed" or "open only 8am-noon" when the site isn't open from <paramref name="start"/> to <paramref name="end"/> (minutes after midnight); null when it is.</returns>
	public static string? NotOpen( SiteHours.Day day, int start, int end )
	{
		if ( !day.IsOpen ) return "closed";

		var open = Enumerable.Range( 0, ( end - start ) / CourtDay.SlotMinutes )
			.Select( i => start + i * CourtDay.SlotMinutes )
			.All( m => day.Ranges.Any( r => Minutes( r.Opens ) <= m && m + CourtDay.SlotMinutes <= Minutes( r.Closes ) ) );

		return open ? null : $"open only {SiteHours.Format( day.Ranges )}";
	}

	/// <returns>Null when the month has no such date: no fifth day 31 in April.</returns>
	private static DateOnly? InMonth( BookingSeries rule, RateDays days, DateOnly first, DateOnly month )
	{
		var length = DateTime.DaysInMonth( month.Year, month.Month );

		if ( rule.WeekOfMonth is not { } week ) return first.Day <= length ? month.AddDays( first.Day - 1 ) : null;

		var dates = Enumerable.Range( 0, length ).Select( month.AddDays ).Where( d => days.HasFlag( BookingDialog.DayFlag( d ) ) ).ToList();

		return week == -1 ? dates[ ^1 ] : week <= dates.Count ? dates[ week - 1 ] : null;
	}

	private static string Ordinal( int week ) => week switch { 1 => "First", 2 => "Second", 3 => "Third", 4 => "Fourth", _ => "Last" };

	private static string Nth( int day ) => day % 10 == 1 && day != 11 ? $"{day}st" : day % 10 == 2 && day != 12 ? $"{day}nd" : day % 10 == 3 && day != 13 ? $"{day}rd" : $"{day}th";

	private static string And(IReadOnlyList<string> names ) => names.Count == 1 ? names[ 0 ] : $"{string.Join( ", ", names.Take( names.Count - 1 ) )} and {names[ ^1 ]}";

	private static TimeOnly Time( int minutes ) => new( minutes / 60 % 24, minutes % 60 );

	private static int Minutes( TimeOnly time ) => time.Hour * 60 + time.Minute;
}
