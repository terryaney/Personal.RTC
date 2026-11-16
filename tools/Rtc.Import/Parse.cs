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
