using System.Globalization;
using System.Text.RegularExpressions;

namespace Rtc.Import;

public static partial class Parse
{
	/// <summary>Whole cents from a plain amount such as "$36" or "$1,250.00"; null when the text is anything else.</summary>
	public static int? Cents( string? text )
	{
		var match = AmountPattern().Match( text ?? "" );
		return match.Success
			? (int)Math.Round( decimal.Parse( match.Groups[ "amount" ].Value, NumberStyles.AllowThousands | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture ) * 100 )
			: null;
	}

	[GeneratedRegex( @"^\s*\$?\s*(?<amount>\d{1,3}(,\d{3})*(\.\d{2})?|\d+(\.\d{2})?)\s*$" )]
	private static partial Regex AmountPattern();
}
