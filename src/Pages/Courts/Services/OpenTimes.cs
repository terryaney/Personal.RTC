using System.Globalization;

namespace Rtc.Web.Pages.Courts;

/// <summary>Court Availability's Open Times: one time ruler and a bar per court, its open time light over booked or closed time (RTC-04).</summary>
public static class OpenTimes
{
	/// <param name="Left">CSS percent from the ruler's start, e.g. "37.5".</param>
	/// <param name="Edge">"start" or "end" when the label must not hang off that end; null otherwise.</param>
	/// <param name="Minor">Dropped on phones, which double the spacing.</param>
	public sealed record Tick( string Left, string Label, string? Edge, bool Minor );

	/// <param name="Left">CSS percent from the ruler's start.</param>
	/// <param name="Width">CSS percent of the ruler.</param>
	/// <param name="Times">"4:30pm-6pm".</param>
	/// <param name="Start">"4:30pm", shown when the full times don't fit.</param>
	/// <param name="Size">How much label fits: "xl", "l", "m", "s", or "" for none; the stylesheet picks the label per screen width.</param>
	public sealed record Bar( string Left, string Width, string Times, string Start, string Size );

	/// <param name="Say">The court's open times as one sentence, for screen readers.</param>
	public sealed record Row( int Court, IReadOnlyList<Bar> Bars, string Say );

	/// <param name="Now">"Now 3:40pm" when the ruler starts at the time of day; null when it starts at opening.</param>
	/// <param name="Lines">CSS percents of the dashed hour lines.</param>
	public sealed record View( string? Now, IReadOnlyList<Tick> Ticks, IReadOnlyList<string> Lines, IReadOnlyList<Row> Rows );

	/// <param name="now">The time of day when <paramref name="day"/> is today; null for another day, which starts at opening.</param>
	/// <returns>Null when the site has no hours that day or none left of them. A day an exception closes keeps its usual ruler, with no open time on it.</returns>
	public static View? For( CourtDay day, TimeOnly? now )
	{
		var hoursShown = day.Hours.Span;
		if ( hoursShown.Count == 0 ) return null;

		var opens = hoursShown.Min( r => Minutes( r.Opens ) );
		var closes = hoursShown.Max( r => Minutes( r.Closes ) );
		var started = now is { } time && Minutes( time ) > opens;
		var from = started ? Minutes( now!.Value ) : opens;
		if ( from >= closes ) return null;

		var span = closes - from;
		var hours = span / 60.0;
		var step = hours <= 3 ? 30 : hours <= 7 ? 60 : hours <= 12 ? 120 : 180;
		double Percent( int minute ) => ( minute - from ) * 100.0 / span;

		var ticks = new List<Tick>();
		var lines = new List<string>();

		for ( var minute = ( from + step - 1 ) / step * step; minute <= closes; minute += step )
		{
			var p = Percent( minute );
			if ( started && p == 0 ) continue;
			if ( p > 0 && p < 100 ) lines.Add( Css( p ) );
			ticks.Add( new Tick( Css( p ), Availability.Short( minute ), p < 3 ? "start" : p > 97 ? "end" : null, minute % ( step * 2 ) != 0 ) );
		}

		var rows = day.Courts.Select( court =>
		{
			var windows = new List<(int From, int To)>();

			for ( var slot = from / CourtDay.SlotMinutes * CourtDay.SlotMinutes; slot < closes; slot += CourtDay.SlotMinutes )
			{
				if ( !day.IsFree( court, slot ) ) continue;

				var a = Math.Max( slot, from );
				var b = Math.Min( slot + CourtDay.SlotMinutes, closes );

				if ( windows.Count > 0 && windows[ ^1 ].To == a ) windows[ ^1 ] = ( windows[ ^1 ].From, b );
				else windows.Add( ( a, b ) );
			}

			var bars = windows.Where( w => w.To > w.From ).Select( w =>
			{
				var width = ( w.To - w.From ) * 100.0 / span;
				var size = width >= 30 ? "xl" : width >= 15 ? "l" : width >= 12 ? "m" : width >= 6 ? "s" : "";

				return new Bar( Css( Percent( w.From ) ), Css( width ), Range( w.From, w.To ), Availability.Short( w.From ), size );
			} ).ToList();

			var say = bars.Count == 0 ? "no open time" : $"open {string.Join( ", ", bars.Select( b => b.Times ) )}";

			return new Row( court, bars, $"Court {court}: {say}" );
		} ).ToList();

		return new View( started ? $"Now {Availability.Short( from )}" : null, ticks, lines, rows );
	}

	/// <returns>"4:30pm-6pm".</returns>
	public static string Range( int from, int to ) => $"{Availability.Short( from )}-{Availability.Short( to )}";

	private static string Css( double percent ) => percent.ToString( "0.###", CultureInfo.InvariantCulture );

	private static int Minutes( TimeOnly time ) => time.Hour * 60 + time.Minute;
}
