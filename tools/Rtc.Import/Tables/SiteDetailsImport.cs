using System.Text.RegularExpressions;
using Rtc.Import.Report;
using Rtc.Web.Data;

namespace Rtc.Import.Tables;

public static partial class SiteDetailsImport
{
	/// <summary>ZIP codes the club confirmed (2026-11-16), keyed by site code: the page's ZIP and the one stored instead.</summary>
	private static readonly Dictionary<string, (string Page, string Stored)> zipFixes = new()
	{
		[ "outdoor" ] = ( "55906", "55901" )
	};

	public static void Import( string pagesPath, SeededSites sites, ImportReport report )
	{
		var blocks = new[]
		{
			( Name: "Indoor", Site: sites.Indoor, Page: "Facilities/Indoor.cshtml" ),
			( Name: "Outdoor", Site: sites.Outdoor, Page: "Facilities/Outdoor.cshtml" )
		};

		var table = report.Table( "Site details", sourceRows: blocks.Length * 2, "Site", "Column", "Source", "Source value", "Stored" );
		var home = File.ReadAllText( Path.Combine( pagesPath, "Index.cshtml" ) );

		foreach ( var block in blocks )
		{
			SetAddress( block.Site, block.Name, block.Page, File.ReadAllText( Path.Combine( pagesPath, block.Page ) ), table );
			SetSummary( block.Site, block.Name, home, table );
		}
	}

	private static void SetAddress( Site site, string siteName, string page, string html, TableReport table )
	{
		var where = $"{siteName} {page} address";
		var address = AddressPattern().Match( html );
		var lines = address.Success
			? Parse.Lines( address.Groups[ "body" ].Value ).Select( Parse.PlainText ).Where( l => l.Length > 0 ).ToArray()
			: [];

		if ( lines is not [ var name, var street, var city, var phoneLine, _ ]
			|| name != $"RTC - {siteName} Site"
			|| !ZipPattern().IsMatch( city )
			|| PhonePattern().Match( phoneLine ) is not { Success: true } phone )
		{
			table.NotParsed( where, address.Value, "Expected name, street, \"City, ST ZIP\", \"P: (NNN) NNN-NNNN\" and map links; address, phone and map left empty" );
			return;
		}

		table.Moved( where, name, "Not imported: Site.Name holds the site's name" );

		if ( zipFixes.TryGetValue( site.Code, out var zipFix ) )
		{
			if ( ZipPattern().Match( city ).Groups[ "zip" ].Value != zipFix.Page )
			{
				table.NotParsed( where, city, $"Approved ZIP fix expects {zipFix.Page}; address, phone and map left empty" );
				return;
			}
			var fixedCity = ZipPattern().Replace( city, zipFix.Stored );
			table.Moved( where, city, $"Stored as \"{fixedCity}\" (club, 2026-11-16)" );
			city = fixedCity;
		}

		site.Address = $"{street}\n{city}";
		site.Phone = phone.Groups[ "phone" ].Value;
		site.MapUrl = $"https://www.google.com/maps/search/?api=1&query={Uri.EscapeDataString( $"{street}, {city}" )}";
		table.Row( siteName, "Address", page, $"{street}\n{city}", site.Address );
		table.Row( siteName, "Phone", page, phoneLine, site.Phone );
		table.Row( siteName, "MapUrl", page, $"{street}, {city}", site.MapUrl );

		var zip = ZipPattern().Match( city ).Groups[ "zip" ].Value;
		foreach ( Match link in LinkPattern().Matches( address.Groups[ "body" ].Value ) )
		{
			var text = Parse.PlainText( link.Groups[ "text" ].Value );
			var href = System.Net.WebUtility.HtmlDecode( link.Groups[ "href" ].Value );
			table.Moved( $"{where} \"{text}\" link", href, text == "see map"
				? "Replaced by a current Google Maps link for the address (Terry, 2026-11-16)"
				: "Not imported: the link is dead (Terry, 2026-11-16)" );

			var linkZip = ZipInLinkPattern().Match( Uri.UnescapeDataString( href ) );
			if ( text == "see map" && linkZip.Success && linkZip.Groups[ "zip" ].Value != zip )
			{
				table.Guess( where, city, $"ZIP {zip} kept as the page says; its map link says {linkZip.Groups[ "zip" ].Value} (Terry, 2026-11-16)" );
			}
		}
	}

	private static void SetSummary( Site site, string siteName, string home, TableReport table )
	{
		var where = $"{siteName} Index.cshtml panel";
		var panel = HomePanelPattern().Matches( home ).FirstOrDefault( m => m.Groups[ "site" ].Value == siteName );
		if ( panel is null )
		{
			table.NotParsed( where, siteName, "No home page panel for this site; Summary left empty" );
			return;
		}

		var source = panel.Groups[ "text" ].Value;
		var ownPage = $"Facilities/{siteName}";
		var text = SelfLinkPattern().Replace( source, link =>
		{
			if ( link.Groups[ "page" ].Value != ownPage )
			{
				return link.Value;
			}
			table.Moved( where, link.Value, "Link to the site's own page removed; its text stays in Summary" );
			return link.Groups[ "text" ].Value;
		} );

		var markdown = Parse.Markdown( text );
		if ( markdown.Removed.Count > 0 )
		{
			table.Guess( where, source, $"Stored as \"{markdown.Text}\" ({string.Join( ", ", markdown.Removed )} removed)" );
		}

		site.Summary = markdown.Text;
		table.Row( siteName, "Summary", "Index.cshtml", source, site.Summary );
	}

	[GeneratedRegex( @"<address>(?<body>.*?)</address>", RegexOptions.Singleline )]
	private static partial Regex AddressPattern();

	[GeneratedRegex( @"\b(?<zip>\d{5})$" )]
	private static partial Regex ZipPattern();

	[GeneratedRegex( @"^P:\s*(?<phone>\(\d{3}\) \d{3}-\d{4})$" )]
	private static partial Regex PhonePattern();

	[GeneratedRegex( @"<a\b[^>]*\bhref=""(?<href>[^""]+)""[^>]*>(?<text>.*?)</a>", RegexOptions.Singleline )]
	private static partial Regex LinkPattern();

	[GeneratedRegex( @"\b(?<zip>\d{5})\b" )]
	private static partial Regex ZipInLinkPattern();

	[GeneratedRegex( @"<h3 class=""panel-title"">(?<site>Indoor|Outdoor) Site</h3>\s*</div>\s*<div class=""panel-body[^""]*"">\s*<p>(?<text>.*?)</p>", RegexOptions.Singleline )]
	private static partial Regex HomePanelPattern();

	[GeneratedRegex( @"<a asp-page=""(?<page>[^""]+)"">(?<text>.*?)</a>", RegexOptions.Singleline )]
	private static partial Regex SelfLinkPattern();
}
