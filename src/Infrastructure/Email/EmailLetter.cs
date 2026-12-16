using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Rtc.Web.Infrastructure;

// Inline styles and layout tables only: many email clients drop <style> blocks and ignore grid/flex.
public static class EmailLetter
{
	public const string ClubName = "Rochester Tennis Connection";

	public const string Paragraph = "margin:16px 0;";

	/// <param name="content">HTML that is already encoded.</param>
	public static string Html( string subject, string content ) =>
		$"""
		<!doctype html>
		<html lang="en">
		<head>
			<meta charset="utf-8">
			<meta name="viewport" content="width=device-width, initial-scale=1">
			<title>{WebUtility.HtmlEncode( subject )}</title>
		</head>
		<body style="margin:0;padding:0;background:#eff2f5;">
			<table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="background:#eff2f5;">
				<tr>
					<td align="center" style="padding:24px 12px;">
						{Card( content )}
					</td>
				</tr>
			</table>
		</body>
		</html>
		""";

	/// <param name="content">HTML that is already encoded.</param>
	private static string Card( string content ) =>
		$"""
		<table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="max-width:600px;background:#ffffff;border:1px solid #d2d8de;font:16px/1.5 Arial,sans-serif;color:#182635;text-align:left;">
			<tr>
				<td style="background:#032d91;color:#ffffff;padding:16px 24px;border-bottom:4px solid #3bab23;font-weight:bold;">{ClubName}</td>
			</tr>
			<tr>
				<td style="padding:0 24px 16px;">{content}</td>
			</tr>
		</table>
		""";
}

/// <summary>A booking email built from its <see cref="Notification"/> wording: greeting, intro, details table, closing and signature.</summary>
public static partial class NotificationLetter
{
	/// <param name="Href">Shows <paramref name="Value"/> as a link; an app path starting <see cref="SiteRoot"/>, which the sender makes absolute.</param>
	/// <param name="Changed">Shown in the green callout, as what changed.</param>
	public sealed record Detail( string Label, string Value, string? Href = null, bool Changed = false );

	/// <summary>Stands for the site's address in a link until the email is sent.</summary>
	public const string SiteRoot = "{{site}}";

	/// <returns><paramref name="path"/> ("~/courts/indoor") as a link the sender makes absolute.</returns>
	public static string Link( string path ) => SiteRoot + path.TrimStart( '~' );

	public sealed record Letter( string Subject, string Text, string Html );

	/// <param name="firstName">Blank greets with "Hi,".</param>
	public static Letter Build( Notification text, Notification signature, string? firstName, IReadOnlyDictionary<string, string?> values, IReadOnlyList<Detail> details )
	{
		var subject = Subject( text.Subject, values );
		var html = new StringBuilder();

		if ( text.Kind != NotificationKind.Signature )
		{
			html.Append( $"<p style=\"{EmailLetter.Paragraph}\">{WebUtility.HtmlEncode( string.IsNullOrWhiteSpace( firstName ) ? "Hi," : $"Hi {firstName.Trim()}," )}</p>" );
			html.Append( Render( text.Intro, values, false ).Html );
			html.Append( Table( details ) );
			html.Append( Render( text.Closing, values, false ).Html );
		}

		html.Append( Render( signature.Intro, values, false ).Html );

		var plain = Plain( html.ToString(), details );

		return new Letter( subject, plain, EmailLetter.Html( subject, html.ToString() ) );
	}

	/// <returns>The subject with its tokens filled in; an unknown or blank token leaves nothing.</returns>
	public static string Subject( string? subject, IReadOnlyDictionary<string, string?> values ) =>
		Spaces().Replace( TokenPattern().Replace( subject ?? "", m => values.GetValueOrDefault( m.Groups[ "name" ].Value.Trim() ) ?? "" ), " " ).Trim();

	/// <summary>Staff markdown as the email shows it: each line break kept, paragraphs spaced for mail apps.</summary>
	/// <param name="preview">Marks unknown and blank tokens, as the editor's preview does.</param>
	public static StaffText.Result Render( string? markdown, IReadOnlyDictionary<string, string?> values, bool preview )
	{
		if ( string.IsNullOrWhiteSpace( markdown ) ) return new StaffText.Result( "", [] );

		var result = StaffText.Render( LineBreaks().Replace( markdown.ReplaceLineEndings( "\n" ), "  \n" ), values, preview );

		return result with { Html = result.Html.Replace( "<p>", $"<p style=\"{EmailLetter.Paragraph}\">", StringComparison.Ordinal ) };
	}

	private static string Table( IReadOnlyList<Detail> details )
	{
		if ( details.Count == 0 ) return "";

		// Every label keeps a 6px left bar, white unless the row changed, so changed and unchanged labels line up.
		var rows = string.Concat( details.Select( d =>
		{
			var fill = d.Changed ? "background-color:#e4f3df;" : "";
			return $"<tr><td style=\"{fill}border-left:6px solid {( d.Changed ? "#3bab23" : "#ffffff" )};color:{( d.Changed ? "#2a7a18" : "#536273" )};padding:4px 16px 4px 10px;vertical-align:top;white-space:nowrap;\">{WebUtility.HtmlEncode( d.Label )}</td><td width=\"100%\" style=\"{fill}font-weight:bold;padding:4px 10px 4px 0;vertical-align:top;\">{Cell( d )}</td></tr>";
		} ) );

		return $"<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\" style=\"margin:16px 0;border-top:1px solid #d2d8de;border-bottom:1px solid #d2d8de;\"><tr><td style=\"padding:12px 0;\"><table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\">{rows}</table></td></tr></table>";
	}

	private static string Cell( Detail detail ) => detail.Href is null
		? WebUtility.HtmlEncode( detail.Value )
		: $"<a href=\"{WebUtility.HtmlEncode( detail.Href )}\" style=\"color:#032d91;\">{WebUtility.HtmlEncode( detail.Value )}</a>";

	private static string Plain( string html, IReadOnlyList<Detail> details )
	{
		var table = details.Count == 0 ? "" : string.Join( "\n", details.Select( d => $"{d.Label}: {d.Href ?? d.Value}" ) ) + "\n\n";
		var text = Tables().Replace( html, table );
		text = Breaks().Replace( text, "\n" );
		text = text.Replace( "</p>", "\n\n", StringComparison.Ordinal ).Replace( "<li>", "- ", StringComparison.Ordinal ).Replace( "</li>", "\n", StringComparison.Ordinal );
		text = WebUtility.HtmlDecode( Tags().Replace( text, "" ) );

		return BlankLines().Replace( text, "\n\n" ).Trim();
	}

	[GeneratedRegex( @"(?<!\\)\[(?<name>[^\[\]\n]+)\]\(\s*value\s*\)", RegexOptions.IgnoreCase )]
	private static partial Regex TokenPattern();

	[GeneratedRegex( @"(?<=\S)[ \t]*\n(?=[ \t]*\S)" )]
	private static partial Regex LineBreaks();

	[GeneratedRegex( @"<table role=""presentation"" width=""100%"".*?</table></td></tr></table>", RegexOptions.Singleline )]
	private static partial Regex Tables();

	[GeneratedRegex( @"<br\s*/?>\s*" )]
	private static partial Regex Breaks();

	[GeneratedRegex( "<[^>]+>" )]
	private static partial Regex Tags();

	[GeneratedRegex( @"\n[ \t]*\n(\s*\n)+" )]
	private static partial Regex BlankLines();

	[GeneratedRegex( @"\s{2,}" )]
	private static partial Regex Spaces();
}
