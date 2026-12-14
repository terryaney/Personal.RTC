using System.Text.RegularExpressions;
using Markdig;
using Markdig.Syntax;

namespace Rtc.Web.Pages.Pros;

/// <summary>A pro's Bio split at its <c>#</c> headings, each part rendered as staff text.</summary>
public static partial class ProBio
{
	/// <param name="Id">The section's element id: "bio-teaching-experience".</param>
	/// <param name="Title">The heading's text; "About" for text before the first heading.</param>
	/// <param name="IsSayings">Nothing but quotes: the page sets them on the sayings board.</param>
	public sealed record Section( string Id, string Title, string Html, bool IsSayings );

	public static IReadOnlyList<Section> For( string? bio, IReadOnlyDictionary<string, string?> values, string pathBase )
	{
		var sections = new List<Section>();
		var ids = new HashSet<string>();
		string? title = null;
		var body = new List<string>();

		void Add()
		{
			var text = string.Join( '\n', body ).Trim();
			body.Clear();
			if ( text == "" ) return;

			var name = title ?? "About";
			var id = "bio-" + Slug( name );
			for ( var n = 2; !ids.Add( id ); n++ ) id = $"bio-{Slug( name )}-{n}";

			var blocks = Markdown.Parse( text );
			var sayings = blocks.Count > 0 && blocks.All( b => b is QuoteBlock );
			sections.Add( new Section( id, name, StaffText.Render( text, values, false, pathBase, callouts: !sayings ).Html, sayings ) );
		}

		foreach ( var line in ( bio ?? "" ).ReplaceLineEndings( "\n" ).Split( '\n' ) )
		{
			var heading = HeadingPattern().Match( line );
			if ( heading.Success )
			{
				Add();
				title = heading.Groups[ "title" ].Value;
				continue;
			}

			body.Add( line );
		}

		Add();
		return sections;
	}

	/// <returns>The section whose heading holds "Teaching Experience" ("Coaching/Teaching Experience" too); null with none.</returns>
	public static Section? Teaching( IReadOnlyList<Section> sections ) =>
		sections.FirstOrDefault( s => s.Title.Contains( "Teaching Experience", StringComparison.OrdinalIgnoreCase ) );

	private static string Slug( string text ) => SlugPattern().Replace( text.ToLowerInvariant(), "-" ).Trim( '-' ) is { Length: > 0 } slug ? slug : "section";

	[GeneratedRegex( @"^#\s+(?<title>.+?)\s*#*\s*$" )]
	private static partial Regex HeadingPattern();

	[GeneratedRegex( "[^a-z0-9]+" )]
	private static partial Regex SlugPattern();
}
