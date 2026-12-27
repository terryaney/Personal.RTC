using System.Globalization;
using System.Text.RegularExpressions;

namespace Rtc.Web.Pages.Admin.Employees;

/// <summary>A clock time as staff type it: "4:15pm", "4:15", "415p" or "8". Without am or pm, 12:00 to 5:45 is afternoon.</summary>
public static partial class TypedTime
{
	/// <returns>The time, or the problem with what was typed.</returns>
	public static (TimeOnly? Time, string? Problem) Read( string? text )
	{
		const string format = "Type a time like 4:15pm.";
		var match = Pattern().Match( text ?? "" );
		if ( !match.Success ) return ( null, format );

		var hour = int.Parse( match.Groups[ 1 ].Value, CultureInfo.InvariantCulture );
		var minute = match.Groups[ 2 ].Success ? int.Parse( match.Groups[ 2 ].Value, CultureInfo.InvariantCulture ) : 0;
		if ( hour is < 1 or > 12 || minute > 59 ) return ( null, format );
		if ( minute % 15 != 0 ) return ( null, "Use 15-minute steps: :00, :15, :30 or :45." );

		var half = match.Groups[ 3 ].Value.ToLowerInvariant();
		hour %= 12;
		if ( half == "p" || half == "" && hour < 6 ) hour += 12;
		return ( new TimeOnly( hour, minute ), null );
	}

	[GeneratedRegex( @"^\s*(\d{1,2}?)(?::?(\d{2}))?\s*(?:([ap])\.?m?\.?)?\s*$", RegexOptions.IgnoreCase )]
	private static partial Regex Pattern();
}