using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace Rtc.Import;

public static partial class Parse
{
	/// <summary>Whole cents from a plain amount such as "$36" or "$1,250.00"; null when the text is anything else.</summary>
	public static int? Cents( string? text )
	{
		var match = AmountPattern().Match( text ?? "" );
		return match.Success ? ToCents( match.Groups[ "amount" ].Value ) : null;
	}

	/// <summary>Cents and the trimmed text after it from "$24/hour (+tax) Monday-Friday 8am-4pm"; null when the text doesn't start with an hourly rate.</summary>
	public static (int Cents, string After)? HourlyRate( string? text )
	{
		var match = HourlyRatePattern().Match( text ?? "" );
		return match.Success ? ( ToCents( match.Groups[ "amount" ].Value ), match.Groups[ "after" ].Value.Trim() ) : null;
	}

	/// <summary>The first "8am-4pm" style range in the text; null when there is none.</summary>
	public static (TimeOnly Start, TimeOnly End)? TimeRange( string? text )
	{
		var match = TimeRangePattern().Match( text ?? "" );
		return match.Success ? ( ToTime( match.Groups[ "start" ] ), ToTime( match.Groups[ "end" ] ) ) : null;
	}

	/// <summary>The number from a plain percentage such as "5%"; null when the text is anything else.</summary>
	public static decimal? Percent( string? text )
	{
		var match = PercentPattern().Match( text ?? "" );
		return match.Success ? decimal.Parse( match.Groups[ "number" ].Value, CultureInfo.InvariantCulture ) : null;
	}

	/// <summary>Dates in the order they appear, with HTML removed; a date with no year takes <paramref name="defaultYear"/>. Null when a date doesn't exist or doesn't fall on the weekday written with it.</summary>
	public static IReadOnlyList<TextDate>? Dates( string? text, int defaultYear )
	{
		var dates = new List<TextDate>();
		foreach ( Match match in DatePattern().Matches( PlainText( text ) ) )
		{
			var numeric = match.Groups[ "nYear" ].Success;
			var yearGuessed = !numeric && !match.Groups[ "year" ].Success;
			var year = numeric ? Int( match.Groups[ "nYear" ] ) : yearGuessed ? defaultYear : Int( match.Groups[ "year" ] );
			var month = numeric
				? Int( match.Groups[ "nMonth" ] )
				: DateTime.ParseExact( match.Groups[ "month" ].Value, "MMMM", CultureInfo.InvariantCulture ).Month;
			var day = Int( numeric ? match.Groups[ "nDay" ] : match.Groups[ "day" ] );

			if ( month is < 1 or > 12 || day < 1 || day > DateTime.DaysInMonth( year, month ) )
			{
				return null;
			}

			var date = new DateOnly( year, month, day );
			if ( match.Groups[ "weekday" ].Success && date.DayOfWeek != Enum.Parse<DayOfWeek>( match.Groups[ "weekday" ].Value ) )
			{
				return null;
			}

			dates.Add( new TextDate( date, yearGuessed ) );
		}
		return dates;
	}

	/// <summary>
	/// First and last date of "June - July", "August" or "May 10th- September 15th", starting in <paramref name="year"/>; a bare month covers the whole month and a range that
	/// crosses New Year ends in the next year. Null when the text is anything else or a date doesn't exist.
	/// </summary>
	public static (DateOnly First, DateOnly Last)? MonthRange( string? text, int year )
	{
		var match = MonthRangePattern().Match( text ?? "" );
		if ( !match.Success )
		{
			return null;
		}

		var firstMonth = MonthNumber( match.Groups[ "m1" ] );
		var firstDay = match.Groups[ "d1" ].Success ? Int( match.Groups[ "d1" ] ) : 1;
		var lastMonth = match.Groups[ "m2" ].Success ? MonthNumber( match.Groups[ "m2" ] ) : firstMonth;
		var lastDayGroup = match.Groups[ "m2" ].Success ? match.Groups[ "d2" ] : match.Groups[ "d1" ];
		var lastYear = lastMonth < firstMonth ? year + 1 : year;
		var lastDay = lastDayGroup.Success ? Int( lastDayGroup ) : DateTime.DaysInMonth( lastYear, lastMonth );

		if ( firstDay < 1 || firstDay > DateTime.DaysInMonth( year, firstMonth ) || lastDay < 1 || lastDay > DateTime.DaysInMonth( lastYear, lastMonth ) )
		{
			return null;
		}

		var first = new DateOnly( year, firstMonth, firstDay );
		var last = new DateOnly( lastYear, lastMonth, lastDay );
		return last < first ? null : ( first, last );
	}

	/// <summary>
	/// First and last date of "June 19-21, 2026", "July 11 2026" or "July 4th"; a missing year takes <paramref name="defaultYear"/> and sets YearGuessed.
	/// Null when the text is anything else or a date doesn't exist.
	/// </summary>
	public static (DateOnly First, DateOnly Last, bool YearGuessed)? DayRange( string? text, int defaultYear )
	{
		var match = DayRangePattern().Match( PlainText( text ) );
		if ( !match.Success )
		{
			return null;
		}

		var yearGuessed = !match.Groups[ "year" ].Success;
		var year = yearGuessed ? defaultYear : Int( match.Groups[ "year" ] );
		var month = MonthNumber( match.Groups[ "month" ] );
		var firstDay = Int( match.Groups[ "d1" ] );
		var lastDay = match.Groups[ "d2" ].Success ? Int( match.Groups[ "d2" ] ) : firstDay;
		var days = DateTime.DaysInMonth( year, month );

		return firstDay < 1 || lastDay < firstDay || lastDay > days
			? null
			: ( new DateOnly( year, month, firstDay ), new DateOnly( year, month, lastDay ), yearGuessed );
	}

	/// <summary>Days from "Daily", "Monday-Friday" or "Saturday & Sunday", Monday first; null when the text is anything else.</summary>
	public static DayOfWeek[]? Weekdays( string? text )
	{
		var value = ( text ?? "" ).Trim();
		if ( value.Equals( "Daily", StringComparison.OrdinalIgnoreCase ) )
		{
			return [ .. Enumerable.Range( 0, 7 ).Select( MondayFirst ) ];
		}

		var range = WeekdayRangePattern().Match( value );
		if ( range.Success )
		{
			var start = MondayIndex( Enum.Parse<DayOfWeek>( range.Groups[ "from" ].Value, ignoreCase: true ) );
			var end = MondayIndex( Enum.Parse<DayOfWeek>( range.Groups[ "to" ].Value, ignoreCase: true ) );
			return [ .. Enumerable.Range( 0, ( end - start + 7 ) % 7 + 1 ).Select( i => MondayFirst( ( start + i ) % 7 ) ) ];
		}

		return WeekdayListPattern().IsMatch( value )
			? [ .. value.Split( '&', ',' ).Select( d => Enum.Parse<DayOfWeek>( d.Trim(), ignoreCase: true ) ).Distinct().OrderBy( MondayIndex ) ]
			: null;
	}

	/// <summary>The text split at each &lt;br&gt; tag.</summary>
	public static string[] Lines( string? html ) => LineBreakPattern().Split( html ?? "" );

	/// <summary>The text with HTML tags removed, entities decoded and whitespace collapsed.</summary>
	public static string PlainText( string? html ) =>
		WhitespacePattern().Replace( WebUtility.HtmlDecode( TagPattern().Replace( html ?? "", " " ) ), " " ).Trim();

	/// <summary>Plain text without one pair of wrapping parentheses, starting with a capital: "(any string except Gut)" gives "Any string except Gut".</summary>
	public static string Note( string? html )
	{
		var text = PlainText( html );
		if ( text.StartsWith( '(' ) && text.EndsWith( ')' ) )
		{
			text = text[ 1..^1 ].Trim();
		}
		return text.Length == 0 ? text : char.ToUpperInvariant( text[ 0 ] ) + text[ 1.. ];
	}

	private static int ToCents( string amount ) =>
		(int)Math.Round( decimal.Parse( amount, NumberStyles.AllowThousands | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture ) * 100 );

	private static TimeOnly ToTime( Group time )
	{
		var match = TimePattern().Match( time.Value );
		var hour = Int( match.Groups[ "hour" ] ) % 12;
		if ( match.Groups[ "half" ].Value.Equals( "pm", StringComparison.OrdinalIgnoreCase ) )
		{
			hour += 12;
		}
		return new TimeOnly( hour, match.Groups[ "minute" ].Success ? Int( match.Groups[ "minute" ] ) : 0 );
	}

	private static int Int( Group group ) => int.Parse( group.Value, CultureInfo.InvariantCulture );

	private static int MonthNumber( Group month ) => DateTime.ParseExact( month.Value, "MMMM", CultureInfo.InvariantCulture ).Month;

	private static int MondayIndex( DayOfWeek day ) => ( (int)day + 6 ) % 7;

	private static DayOfWeek MondayFirst( int index ) => (DayOfWeek)( ( index + 1 ) % 7 );

	private const string MonthNames = "January|February|March|April|May|June|July|August|September|October|November|December";
	private const string DayNames = "Monday|Tuesday|Wednesday|Thursday|Friday|Saturday|Sunday";

	[GeneratedRegex( @"^\s*(?<m1>" + MonthNames + @")(?:\s+(?<d1>\d{1,2})(?:st|nd|rd|th)?)?\s*(?:-\s*(?<m2>" + MonthNames + @")(?:\s+(?<d2>\d{1,2})(?:st|nd|rd|th)?)?)?\s*$" )]
	private static partial Regex MonthRangePattern();

	[GeneratedRegex( @"^(?<month>" + MonthNames + @")\s+(?<d1>\d{1,2})(?:st|nd|rd|th)?(?:\s*-\s*(?<d2>\d{1,2})(?:st|nd|rd|th)?)?(?:,?\s*(?<year>\d{4}))?$" )]
	private static partial Regex DayRangePattern();

	[GeneratedRegex( @"^(?<from>" + DayNames + @")\s*-\s*(?<to>" + DayNames + @")$", RegexOptions.IgnoreCase )]
	private static partial Regex WeekdayRangePattern();

	[GeneratedRegex( @"^(" + DayNames + @")(\s*[&,]\s*(" + DayNames + @"))*$", RegexOptions.IgnoreCase )]
	private static partial Regex WeekdayListPattern();

	[GeneratedRegex( @"^\s*\$?\s*(?<amount>\d{1,3}(,\d{3})*(\.\d{2})?|\d+(\.\d{2})?)\s*$" )]
	private static partial Regex AmountPattern();

	[GeneratedRegex( @"^\s*\$\s*(?<amount>\d+(\.\d{2})?)\s*/\s*hour\s*(\(\+tax\))?(?<after>.*)$", RegexOptions.IgnoreCase | RegexOptions.Singleline )]
	private static partial Regex HourlyRatePattern();

	[GeneratedRegex( @"(?<start>\d{1,2}(:\d{2})?\s*[ap]m)\s*-\s*(?<end>\d{1,2}(:\d{2})?\s*[ap]m)", RegexOptions.IgnoreCase )]
	private static partial Regex TimeRangePattern();

	[GeneratedRegex( @"^(?<hour>\d{1,2})(:(?<minute>\d{2}))?\s*(?<half>[ap]m)$", RegexOptions.IgnoreCase )]
	private static partial Regex TimePattern();

	[GeneratedRegex( @"^\s*(?<number>\d+(\.\d+)?)\s*%\s*$" )]
	private static partial Regex PercentPattern();

	[GeneratedRegex( @"\b(?<nMonth>\d{1,2})/(?<nDay>\d{1,2})/(?<nYear>\d{4})\b|(?:(?<weekday>Monday|Tuesday|Wednesday|Thursday|Friday|Saturday|Sunday),?\s+)?\b(?<month>January|February|March|April|May|June|July|August|September|October|November|December)\s+(?<day>\d{1,2})(?:st|nd|rd|th)?\b(?:,?\s*(?<year>\d{4})\b)?" )]
	private static partial Regex DatePattern();

	[GeneratedRegex( @"<br\s*/?>", RegexOptions.IgnoreCase )]
	private static partial Regex LineBreakPattern();

	[GeneratedRegex( @"<[^>]*>" )]
	private static partial Regex TagPattern();

	[GeneratedRegex( @"\s+" )]
	private static partial Regex WhitespacePattern();
}

public readonly record struct TextDate( DateOnly Date, bool YearGuessed );
