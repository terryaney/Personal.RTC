namespace Rtc.Web.Pages.Admin;

/// <summary>The formats the Formatting pane (<c>_FormattingPane</c>) lists, in its groups.</summary>
public static class FormatSamples
{
	/// <param name="Code">The sample as staff type it; Insert puts it in the text box.</param>
	/// <param name="Tags">More words its search finds it by.</param>
	/// <param name="Apply">For a text format: what Apply puts in place of the selected words, which <c>{text}</c> stands for; null for a sample Insert adds.</param>
	/// <param name="Block">The sample goes on lines of its own.</param>
	/// <param name="Note">A line under what it shows; null with none.</param>
	public sealed record Format( string Title, string Code, string Tags, string? Apply = null, bool Block = false, string? Note = null );

	public sealed record Group( string Title, IReadOnlyList<Format> Formats );

	public static readonly IReadOnlyList<Group> All =
	[
		new( "Page Elements",
		[
			new( "Section Heading", "# Teaching Experience", "heading header title section h1 #", Block: true, Note: "On its own line, with a blank line before it." ),
			new( "List Items", "- Courts are open daily\n- Bring water", "list bullet bullets item items dash", Block: true ),
			new( "Multi-Line List Item", "- Indoor courts \\\n  open at 6:00 AM\n- Bring water", "list bullet item multi line wrap break backslash", Block: true,
				Note: "End the line with \\ and start the next with two spaces." ),
			new( "Callout", "> **Bring water.** Courts get warm\n> in July.", "callout box highlight note quote green >", Block: true,
				Note: "Start each line with >; a blank line ends it." ),
			new( "Blank Line Between Paragraphs", "Registration opens August 10.\n\nCall the desk to sign up.", "paragraph paragraphs blank line spacing new line break", Block: true )
		] ),
		new( "Links",
		[
			new( "Link to a Site Page", "[Click for more details](/events/adult-doubles-tournament)", "link url page site address href",
				Note: "Copy everything in the page's address after www.rochestertennis.com. Opens in the same tab." ),
			new( "Link to a PDF or Another Site", "[Indoor Brochure](/documents/Indoor_Brochure.pdf)", "link url pdf document brochure website external http https",
				Note: "PDFs and other sites open in a new tab." ),
			new( "Phone Link", "[Call us](tel:5072884851)", "link phone call tel number", Note: "Opens the phone app." ),
			new( "Email Link", $"[Email us](mailto:{Shared.PublicLayout.Email})", "link email mail mailto", Note: "Opens the email app." )
		] ),
		new( "Text Formats",
		[
			new( "Bold", "**Bold**", "bold strong heavy font", Apply: "**{text}**", Note: "[Bold](bold) works too." ),
			new( "Italics", "*Italics*", "italics italic emphasis slant font", Apply: "*{text}*", Note: "[Italics](italics) works too." ),
			new( "Underline", "[Underlined](underline)", "underline underlined font", Apply: "[{text}](underline)" ),
			new( "Color", "[In red](color: red)", "color colour red blue green font", Apply: "[{text}](color: red)", Note: "A color name, or a code like #032d91." ),
			new( "Several at Once", "[Both](bold; color: #032d91)", "several multiple combine both bold color font", Apply: "[{text}](bold; color: #032d91)" )
		] ),
		new( "Data Value Support",
		[
			new( "Link With a Data Value", "[Only [indoor.site.guest-fee](value) a visit](/indoor)", "link data value token price key" ),
			new( "Formatted Data Value", "[[indoor.site.guest-fee](value)](bold; color: red)", "data value token bold color format key" )
		] )
	];
}
