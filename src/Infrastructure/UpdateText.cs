using System.Net;
using System.Text.RegularExpressions;

namespace Rtc.Web.Infrastructure;

/// <summary>A What's New update's text: staff text in which a <c>[label](show-more)</c> line ends what the card shows, the rest opening under that label.</summary>
public static partial class UpdateText
{
	/// <summary>Characters of plain text a card shows before the editor warns that its text is long.</summary>
	public const int LongLength = 400;

	public const string LongNote = "This text is long for a card. Put a line like [Show More](show-more) where the card should stop; the rest opens from that link.";

	/// <param name="Label">The Show More line's text; null when the text has none.</param>
	/// <param name="Rest">The markdown after the Show More line; null when there's none.</param>
	public sealed record Parts( string Lead, string? Label, string? Rest );

	/// <returns>The text split at its first Show More line.</returns>
	public static Parts Split( string? markdown )
	{
		var text = markdown ?? "";
		var match = ShowMorePattern().Match( text );

		return match.Success
			? new( text[ ..match.Index ], match.Groups[ "label" ].Value.Trim(), text[ ( match.Index + match.Length ).. ] )
			: new( text, null, null );
	}

	/// <summary>Renders the text as <see cref="StaffText.Render"/> does, the part after a Show More line inside a <c>details</c> whose summary is its label.</summary>
	public static StaffText.Result Render( string? markdown, IReadOnlyDictionary<string, string?> values, bool preview, string pathBase = "" )
	{
		var parts = Split( markdown );
		var lead = StaffText.Render( parts.Lead, values, preview, pathBase );

		if ( parts.Label is null || string.IsNullOrWhiteSpace( parts.Rest ) ) return lead;

		var rest = StaffText.Render( parts.Rest, values, preview, pathBase );
		var html = $"<div class=\"rtc-more\"><div class=\"rtc-more-lead\">{lead.Html}</div>"
			+ $"<details class=\"rtc-more-rest\"><summary>{WebUtility.HtmlEncode( parts.Label )}</summary>{rest.Html}"
			+ "<button type=\"button\" class=\"rtc-more-less\" data-show-less>Show Less</button></details></div>";

		return new( html, [ .. lead.Problems.Concat( rest.Problems ).DistinctBy( p => p.Message ) ] );
	}

	/// <returns>True when the card would show more than <see cref="LongLength"/> characters before any Show More line.</returns>
	public static bool IsLong( string? markdown, IReadOnlyDictionary<string, string?> values )
	{
		var html = StaffText.Render( Split( markdown ).Lead, values, preview: false ).Html;
		var text = WebUtility.HtmlDecode( TagPattern().Replace( html, " " ) );

		return WhiteSpacePattern().Replace( text, " " ).Trim().Length > LongLength;
	}

	[GeneratedRegex( @"^[ \t]*\[(?<label>[^\]\r\n]+)\]\(show-more\)[ \t]*\r?$\n?", RegexOptions.Multiline | RegexOptions.IgnoreCase )]
	private static partial Regex ShowMorePattern();

	[GeneratedRegex( "<[^>]+>" )]
	private static partial Regex TagPattern();

	[GeneratedRegex( @"\s+" )]
	private static partial Regex WhiteSpacePattern();
}
