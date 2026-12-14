using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Markdig;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Renderers.Html.Inlines;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Rtc.Web.Infrastructure;

/// <summary>
/// Renders the markdown staff write: value tokens <c>[name](value)</c>, formatting commands <c>[text](bold; color: red)</c>,
/// and links limited to http, https, tel, mailto and site paths. Raw HTML is never rendered.
/// </summary>
public static partial class StaffText
{
	/// <param name="Blocks">True when Save must refuse the text; false for a reminder (a value that's blank right now).</param>
	public sealed record Problem( string Message, bool Blocks );

	public sealed record Result( string Html, IReadOnlyList<Problem> Problems )
	{
		public bool Blocks => Problems.Any( p => p.Blocks );
	}

	/// <summary>The rule message for any staff text field whose preview has a blocking problem.</summary>
	public const string Rule = "Use only the data values listed below and the formatting in the help; the preview marks what to fix.";

	private const string CommandScheme = "rtc-command:";
	private const char MarkStart = '';
	private const char MarkEnd = '';

	private static readonly string[] commands = [ "bold", "italics", "underline", "color" ];
	private static readonly MarkdownPipeline pipeline = new MarkdownPipelineBuilder().DisableHtml().Build();

	/// <param name="values">Token values by name (any case); a null value is blank right now.</param>
	/// <param name="preview">Marks problems in the HTML; the public page leaves them out.</param>
	/// <param name="pathBase">Prefixed to links that start with <c>/</c>, e.g. <c>/rtc</c>.</param>
	/// <param name="callouts">Renders each <c>&gt;</c> block as a green callout; false leaves plain blockquotes (a pro's sayings board).</param>
	public static Result Render( string? markdown, IReadOnlyDictionary<string, string?> values, bool preview, string pathBase = "", bool callouts = true )
	{
		var problems = new List<Problem>();
		var marks = new List<string>();

		string Mark( string html )
		{
			marks.Add( html );
			return $"{MarkStart}{marks.Count - 1}{MarkEnd}";
		}

		var text = TokenPattern().Replace( markdown ?? "", match =>
		{
			var name = match.Groups[ "name" ].Value.Trim();

			if ( !values.TryGetValue( name, out var value ) )
			{
				problems.Add( new( $"Unknown data value: {name}", true ) );
				return Mark( $"<mark class=\"staff-text-problem\" title=\"Unknown data value\">{WebUtility.HtmlEncode( name )}</mark>" );
			}

			if ( string.IsNullOrWhiteSpace( value ) )
			{
				problems.Add( new( $"{name} is blank now, so nothing shows in its place.", false ) );
				return Mark( "<mark class=\"staff-text-blank\" title=\"" + WebUtility.HtmlEncode( name ) + "\">(blank now)</mark>" );
			}

			return Escape( value );
		} );

		text = CommandLinkPattern().Replace( text, match =>
		{
			var target = match.Groups[ "target" ].Value;
			return IsUrl( target ) || !CommandListPattern().IsMatch( target )
				? match.Value
				: $"]({CommandScheme}{Uri.EscapeDataString( target )})";
		} );

		var document = Markdown.Parse( text, pipeline );

		// Staff text sits under its page's h1 and h2, so staff type "#" for a section heading and it renders as h3.
		foreach ( var heading in document.Descendants<HeadingBlock>() )
		{
			heading.Level = Math.Min( heading.Level + 2, 6 );
		}

		if ( callouts )
		{
			foreach ( var quote in document.Descendants<QuoteBlock>() )
			{
				quote.GetAttributes().AddClass( "rtc-callout" );
			}
		}

		using var writer = new StringWriter( CultureInfo.InvariantCulture );
		var renderer = new HtmlRenderer( writer );
		pipeline.Setup( renderer );
		renderer.ObjectRenderers.ReplaceOrAdd<LinkInlineRenderer>( new StaffLinkRenderer( problems, preview, pathBase ) );
		renderer.ObjectRenderers.ReplaceOrAdd<AutolinkInlineRenderer>( new StaffAutolinkRenderer( problems, preview ) );
		renderer.Render( document );
		writer.Flush();

		var html = MarkPattern().Replace( writer.ToString(), m => preview ? marks[ int.Parse( m.Groups[ 1 ].Value, CultureInfo.InvariantCulture ) ] : "" );

		return new Result( html, [ .. problems.DistinctBy( p => p.Message ) ] );
	}

	/// <returns>Every value token name in <paramref name="markdown"/>, lower case.</returns>
	public static IEnumerable<string> TokenNames( string? markdown ) =>
		TokenPattern().Matches( markdown ?? "" ).Select( m => m.Groups[ "name" ].Value.Trim().ToLowerInvariant() );

	/// <summary>Backslash-escapes every ASCII punctuation mark, so a value is shown as typed and can't add formatting.</summary>
	private static string Escape( string value )
	{
		var text = new StringBuilder();

		foreach ( var c in value.ReplaceLineEndings( " " ) )
		{
			if ( char.IsAsciiLetterOrDigit( c ) || !char.IsAscii( c ) || char.IsWhiteSpace( c ) )
			{
				text.Append( c );
			}
			else
			{
				text.Append( '\\' ).Append( c );
			}
		}

		return text.ToString();
	}

	private static bool IsUrl( string target ) =>
		target.StartsWith( '/' ) || UrlSchemePattern().IsMatch( target );

	/// <returns>True for the links staff text may hold: https, http, tel, mailto, or a site path starting with one <c>/</c>.</returns>
	public static bool IsAllowedUrl( string url ) =>
		url.StartsWith( '/' ) && !url.StartsWith( "//", StringComparison.Ordinal )
		|| url.StartsWith( "http://", StringComparison.OrdinalIgnoreCase )
		|| url.StartsWith( "https://", StringComparison.OrdinalIgnoreCase )
		|| url.StartsWith( "tel:", StringComparison.OrdinalIgnoreCase )
		|| url.StartsWith( "mailto:", StringComparison.OrdinalIgnoreCase );

	/// <returns>An allowed link's href, with the path base before a site path, and whether it opens in a new tab (other sites and PDFs).</returns>
	public static ( string Href, bool NewTab ) Link( string url, string pathBase ) => (
		url.StartsWith( '/' ) ? pathBase + url : url,
		url.StartsWith( "http", StringComparison.OrdinalIgnoreCase ) || url.EndsWith( ".pdf", StringComparison.OrdinalIgnoreCase )
	);

	private static string ProblemMark( string title ) => $"<mark class=\"staff-text-problem\" title=\"{WebUtility.HtmlEncode( title )}\">";

	private sealed class StaffLinkRenderer( List<Problem> problems, bool preview, string pathBase ) : LinkInlineRenderer
	{
		protected override void Write( HtmlRenderer renderer, LinkInline link )
		{
			var url = link.Url ?? "";

			if ( link.IsImage )
			{
				WriteProblem( renderer, link, $"Pictures can't go in text: {url}" );
			}
			else if ( url.StartsWith( CommandScheme, StringComparison.Ordinal ) )
			{
				WriteCommands( renderer, link, Uri.UnescapeDataString( url[ CommandScheme.Length.. ] ) );
			}
			else if ( !IsAllowedUrl( url ) )
			{
				WriteProblem( renderer, link, $"Links must start with https://, http://, tel:, mailto: or /: {url}" );
			}
			else
			{
				var ( href, newTab ) = Link( url, pathBase );
				link.Url = href;

				if ( newTab )
				{
					link.GetAttributes().AddPropertyIfNotExist( "target", "_blank" );
					link.GetAttributes().AddPropertyIfNotExist( "rel", "noopener" );
				}

				base.Write( renderer, link );
			}
		}

		private void WriteCommands( HtmlRenderer renderer, LinkInline link, string list )
		{
			var open = new StringBuilder();
			var close = new StringBuilder();
			var unknown = new List<string>();

			foreach ( var part in list.Split( ';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries ) )
			{
				var colon = part.IndexOf( ':' );
				var key = ( colon < 0 ? part : part[ ..colon ] ).Trim().ToLowerInvariant();
				var value = colon < 0 ? null : part[ ( colon + 1 ).. ].Trim();

				switch ( key )
				{
					case "bold" when value is null:
						open.Append( "<strong>" );
						close.Insert( 0, "</strong>" );
						break;
					case "italics" when value is null:
						open.Append( "<em>" );
						close.Insert( 0, "</em>" );
						break;
					case "underline" when value is null:
						open.Append( "<span style=\"text-decoration: underline\">" );
						close.Insert( 0, "</span>" );
						break;
					case "color" when value is not null && ColorPattern().IsMatch( value ):
						open.Append( $"<span style=\"color: {value}\">" );
						close.Insert( 0, "</span>" );
						break;
					default:
						unknown.Add( part );
						break;
				}
			}

			foreach ( var part in unknown )
			{
				problems.Add( new( commands.Contains( part.Split( ':' )[ 0 ].Trim().ToLowerInvariant() )
					? $"This formatting needs a different value: {part}"
					: $"Unknown formatting: {part}", true ) );
			}

			var marked = preview && unknown.Count > 0;

			if ( marked )
			{
				renderer.Write( ProblemMark( string.Join( "; ", unknown ) ) );
			}

			renderer.Write( open.ToString() );
			renderer.WriteChildren( link );
			renderer.Write( close.ToString() );

			if ( marked )
			{
				renderer.Write( "</mark>" );
			}
		}

		private void WriteProblem( HtmlRenderer renderer, LinkInline link, string message )
		{
			problems.Add( new( message, true ) );

			if ( preview )
			{
				renderer.Write( ProblemMark( message ) );
			}

			renderer.WriteChildren( link );

			if ( preview )
			{
				renderer.Write( "</mark>" );
			}
		}
	}

	private sealed class StaffAutolinkRenderer( List<Problem> problems, bool preview ) : AutolinkInlineRenderer
	{
		protected override void Write( HtmlRenderer renderer, AutolinkInline link )
		{
			if ( link.IsEmail || IsAllowedUrl( link.Url ) )
			{
				base.Write( renderer, link );
				return;
			}

			var message = $"Links must start with https://, http://, tel:, mailto: or /: {link.Url}";
			problems.Add( new( message, true ) );

			if ( preview )
			{
				renderer.Write( ProblemMark( message ) );
			}

			renderer.WriteEscape( link.Url );

			if ( preview )
			{
				renderer.Write( "</mark>" );
			}
		}
	}

	/// <summary><c>[name](value)</c>; the name may be anything but brackets, so a misspelt one is still caught.</summary>
	[GeneratedRegex( @"(?<!\\)\[(?<name>[^\[\]\n]+)\]\(\s*value\s*\)", RegexOptions.IgnoreCase )]
	private static partial Regex TokenPattern();

	[GeneratedRegex( @"(?<!\\)\]\((?<target>[^()\n]*)\)" )]
	private static partial Regex CommandLinkPattern();

	/// <summary>One or more <c>key</c> or <c>key: value</c> separated by <c>;</c>, with no <c>/</c> (so it isn't a path or URL).</summary>
	[GeneratedRegex( @"^\s*[A-Za-z][A-Za-z-]*\s*(:\s*[^;:/]*)?(\s*;\s*[A-Za-z][A-Za-z-]*\s*(:\s*[^;:/]*)?)*\s*;?\s*$" )]
	private static partial Regex CommandListPattern();

	[GeneratedRegex( @"^(https?|tel|mailto):", RegexOptions.IgnoreCase )]
	private static partial Regex UrlSchemePattern();

	[GeneratedRegex( @"^([A-Za-z]+|#[0-9A-Fa-f]{3}|#[0-9A-Fa-f]{6})$" )]
	private static partial Regex ColorPattern();

	[GeneratedRegex( "(\\d+)" )]
	private static partial Regex MarkPattern();
}
