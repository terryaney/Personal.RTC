using System.Text;
using System.Text.RegularExpressions;
using Rtc.Import.Report;

namespace Rtc.Import.Tables;

public static partial class ProImport
{
	private sealed record Card( string Page, string Name, string Photo, string[] Highlights );

	private sealed record Section( string Heading, string Content );

	/// <summary>Fact lines that fill a <see cref="Pro"/> field instead of the Bio.</summary>
	private static readonly HashSet<string> FactFields = new( [ "Birthplace", "Resides", "Education" ], StringComparer.OrdinalIgnoreCase );

	/// <summary>Typo fixes Terry approved (2026-11-16), keyed by pro page; applied to its index card and its page.</summary>
	private static readonly Dictionary<string, (string Typo, string Fix)[]> typoFixes = new( StringComparer.OrdinalIgnoreCase )
	{
		[ "Butorac.Tim" ] = [ ( "1071-75", "1971-75" ) ],
		[ "Heiden.Josh" ] = [ ( "thata", "that" ) ],
		[ "Kauss.John" ] = [ ( "Healthcub", "Healthclub" ), ( "Whitebear Lake", "White Bear Lake" ) ]
	};

	/// <summary>Bullets Terry approved joining to the bullet before them (2026-11-16), keyed by pro page; the value is how the continued bullet starts.</summary>
	private static readonly Dictionary<string, string[]> joinedBullets = new( StringComparer.OrdinalIgnoreCase )
	{
		[ "Grabowski.Erich" ] = [ "Coach of the year in 2000" ]
	};

	/// <summary>Sections the club asked to remove (2026-11-16), keyed by pro page; the value is the section heading.</summary>
	private static readonly Dictionary<string, string[]> removedSections = new( StringComparer.OrdinalIgnoreCase )
	{
		[ "Grabowski.Erich" ] = [ "Playing Experience" ]
	};

	/// <summary>Facts Terry supplied that the old page lacks, keyed by pro page; a fact the page has wins.</summary>
	private static readonly Dictionary<string, (string Label, string Value)[]> addedFacts = new( StringComparer.OrdinalIgnoreCase )
	{
		[ "Staniszewska.Korni" ] = [ ( "Resides", "Rochester, MN" ) ]
	};

	/// <summary>Wording from the club's Staff sheet Terry approved (2026-11-29), keyed by pro page; applied after <see cref="typoFixes"/>, to its index card and its page.</summary>
	private static readonly Dictionary<string, (string Old, string New)[]> sheetWording = new( StringComparer.OrdinalIgnoreCase )
	{
		[ "Kauss.John" ] =
		[
			( "Interlochen Country Club", "Interlachen Country Club" ),
			( "Woodale Tennis and Healthclub, White Bear Lake Tennis and Life Center", "Wooddale Tennis Club, White Bear Lifetime Fitness" ),
			( "Four time All-American", "Four year All-American at Gustavus Adolphus" )
		],
		[ "Butorac.Jeff" ] =
		[
			( "Four years John Marshall Varsity and All-Conference player", "Letter winner and four-time All-Conference player for John Marshall" ),
			( "St. John's University class of '07", "St. John's University class of '07; Masters in Kinesiology and Coaching" )
		],
		[ "Heiden.Josh" ] = [ ( "All-American at Gustavus", "Division III All-American at Gustavus" ) ]
	};

	/// <summary>Bullets from the club's Staff sheet Terry approved (2026-11-29), keyed by pro page, added to the end of the Bio section named.</summary>
	private static readonly Dictionary<string, (string Section, string Bullet)[]> sheetBullets = new( StringComparer.OrdinalIgnoreCase )
	{
		[ "Butorac.Tim" ] =
		[
			( "Teaching Experience", "USPTA Professional" ),
			( "Playing Experience", "Continues to compete in sectional and national tournaments" )
		],
		[ "Heiden.Josh" ] =
		[
			( "Teaching Experience", "USPTA Certified Professional" ),
			( "Teaching Experience", "Former Head Coach, Century High School girls' tennis" ),
			( "Teaching Experience", "Former Head Coach, John Marshall High School boys' tennis" ),
			( "Teaching Experience", "Former Assistant Coach, Carleton College men's tennis" )
		],
		[ "Butorac.Jeff" ] = [ ( "Teaching Experience", "Author of *Inner Rival - Silencing the Negativity Within*" ) ],
		[ "Staniszewska.Korni" ] = [ ( "Playing Experience", "Career-high national rankings: #6 in singles and #3 in doubles (Division II)" ) ]
	};

	/// <summary>Role and start year from the club's Staff sheet (Terry, 2026-11-29), keyed by pro page.</summary>
	private static readonly Dictionary<string, (string? Role, int? StartYear)> sheetProfile = new( StringComparer.OrdinalIgnoreCase )
	{
		[ "Butorac.Tim" ] = ( "Director of Rochester Tennis Connection", null ),
		[ "Lee.Dang" ] = ( null, 2023 ),
		[ "Butorac.Jeff" ] = ( null, 2002 )
	};

	/// <summary>Names that replace the index card's, by page (Terry, 2026-12-13).</summary>
	private static readonly Dictionary<string, string> nameFixes = new( StringComparer.OrdinalIgnoreCase )
	{
		[ "Staniszewska.Korni" ] = "Korni Staniszewska"
	};

	/// <summary>Pages moved to a set place in the Pros order, from 0 (Terry, 2026-12-13).</summary>
	private static readonly (string Page, int Place)[] placed = [ ( "Staniszewska.Korni", 1 ) ];

	private sealed record NewPro( string Slug, string Name, string Photo, int? StartYear, string? Education, string Bio );

	/// <summary>Pros on the club's Staff sheet with no old-site page (Terry, 2026-11-29); added after the old site's pros, with a stock photo from Import:ProPhotosPath (Terry, 2026-11-30).</summary>
	private static readonly NewPro[] sheetPros =
	[
		new( "ani-bulbulian", "Ani Bulbulian", "silhouette-female.webp", 2021, null, """
			# Teaching Experience

			- Coached Lourdes High School women's tennis, 2021
			- Rochester Tennis Connection since 2021

			# Playing Experience

			- Rochester Mayo High School varsity, 2015-2021
			- UW-La Crosse, 2022-2023
			""" ),
		new( "ivana-nemet", "Ivana Nemet", "silhouette-female.webp", null,"Nova Southeastern University", """
			# Playing Experience

			- 14U and 16U Vojvodina Cup Champion
			- Nova Southeastern University, 2017-2021, undefeated her junior and senior years
			- Student-Athlete Advisory Committee (SAAC) representative
			- ITA Scholar Athlete, 2018-2021
			""" )
	];

	/// <summary>The Staff sheet pros' stock photo, by slug, as a file name in Import:ProPhotosPath.</summary>
	public static IReadOnlyDictionary<string, string> StockPhotos { get; } = sheetPros.ToDictionary( p => p.Slug, p => p.Photo );

	/// <returns>The imported pros by their photo's file name in the old img/pros folder.</returns>
	public static IReadOnlyDictionary<string, Pro> Import( string pagesPath, RtcDbContext db, ImportReport report )
	{
		var byPhoto = new Dictionary<string, Pro>( StringComparer.OrdinalIgnoreCase );
		var folder = Path.Combine( pagesPath, "Pros" );
		var pages = Directory.GetFiles( folder, "*.cshtml" )
			.Select( f => Path.GetFileNameWithoutExtension( f ) )
			.Where( p => p != "Index" )
			.ToHashSet( StringComparer.OrdinalIgnoreCase );

		var table = report.Table( "Pro", sourceRows: pages.Count, "Sort", "Slug", "Name", "Birthplace", "Resides", "Education", "Bio" );
		var cards = CardPattern().Matches( File.ReadAllText( Path.Combine( folder, "Index.cshtml" ) ) )
			.Select( m => new Card(
				m.Groups[ "page" ].Value,
				Parse.PlainText( m.Groups[ "name" ].Value ),
				m.Groups[ "photo" ].Value,
				[ .. ItemPattern().Matches( m.Groups[ "items" ].Value ).Select( i => i.Groups[ "text" ].Value ) ] ) )
			.ToList();

		foreach ( var ( page, place ) in placed )
		{
			if ( cards.FindIndex( c => c.Page.Equals( page, StringComparison.OrdinalIgnoreCase ) ) is var at and >= 0 )
			{
				var card = cards[ at ];
				cards.RemoveAt( at );
				cards.Insert( Math.Min( place, cards.Count ), card );
				table.Moved( "Pros/Index.cshtml", card.Name, $"Moved to place {place + 1} in the Pros order (Terry, 2026-12-13)" );
			}
		}

		foreach ( var page in pages.Where( p => !cards.Any( c => c.Page.Equals( p, StringComparison.OrdinalIgnoreCase ) ) ) )
		{
			table.NotParsed( $"Pros/{page}.cshtml", page, "No card on the Pros index page; not imported" );
		}

		foreach ( var page in typoFixes.Keys.Concat( joinedBullets.Keys ).Concat( removedSections.Keys ).Concat( sheetWording.Keys ).Concat( sheetBullets.Keys ).Concat( sheetProfile.Keys ).Distinct( StringComparer.OrdinalIgnoreCase ).Where( p => !cards.Any( c => c.Page.Equals( p, StringComparison.OrdinalIgnoreCase ) ) ) )
		{
			table.NotParsed( $"Pros/{page}.cshtml", page, "Has approved fixes but no pro" );
		}

		var sections = new List<(string Pro, Section Section)>();
		var sort = 0;
		foreach ( var card in cards )
		{
			var where = $"Pros/{card.Page}.cshtml";
			if ( !pages.Contains( card.Page ) )
			{
				table.NotParsed( "Pros/Index.cshtml", card.Name, $"Its card links to {where}, which doesn't exist; not imported" );
				continue;
			}

			var html = File.ReadAllText( Path.Combine( folder, $"{card.Page}.cshtml" ) );
			var highlights = card.Highlights;
			Replace( typoFixes, "Approved typo fix matches nothing", "Terry, 2026-11-16" );
			Replace( sheetWording, "Staff sheet wording matches nothing", "club's Staff sheet, Terry, 2026-11-29" );

			void Replace( Dictionary<string, (string Old, string New)[]> pairs, string missing, string source )
			{
				foreach ( var ( typo, fix ) in pairs.GetValueOrDefault( card.Page ) ?? [] )
				{
					var pattern = new Regex( $@"\b{Regex.Escape( typo )}\b" );
					var count = pattern.Count( html ) + highlights.Sum( h => pattern.Count( h ) );
					if ( count == 0 )
					{
						table.NotParsed( where, typo, missing );
						continue;
					}

					html = pattern.Replace( html, fix );
					highlights = [ .. highlights.Select( h => pattern.Replace( h, fix ) ) ];
					table.Moved( where, typo, $"Changed to \"{fix}\" ({count} on the page and its index card; {source})" );
				}
			}

			foreach ( var start in joinedBullets.GetValueOrDefault( card.Page ) ?? [] )
			{
				var pattern = new Regex( $@"<li>(?<first>(?:(?!</li>).)*)</li>\s*<li>(?<rest>{Regex.Escape( start )}(?:(?!</li>).)*)</li>", RegexOptions.Singleline );
				if ( pattern.Matches( html ) is not [ var split ] )
				{
					table.NotParsed( where, start, "Approved bullet join doesn't match exactly one pair of bullets" );
					continue;
				}

				var first = split.Groups[ "first" ].Value;
				var joined = $"{first.TrimEnd()} {split.Groups[ "rest" ].Value.TrimStart()}";
				html = html.Replace( split.Value, $"<li>{joined}</li>" );
				highlights = [ .. highlights.Select( h => h == first ? joined : h ) ];
				table.Moved( where, split.Groups[ "rest" ].Value, "Joined to the bullet before it, on the page and its index card (Terry, 2026-11-16)" );
			}

			foreach ( Match comment in CommentPattern().Matches( html ) )
			{
				table.Moved( where, Parse.PlainText( comment.Groups[ "text" ].Value ), "Not imported: commented out on the old page" );
			}
			html = CommentPattern().Replace( html, "" );

			var name = Parse.PlainText( HeadingPattern().Match( html ).Groups[ "name" ].Value );
			if ( name != card.Name )
			{
				table.NotParsed( where, name, $"The page heading differs from its index card \"{card.Name}\"; not imported" );
				continue;
			}

			var body = BodyPattern().Match( html );
			if ( !body.Success || body.Groups[ "photo" ].Value != card.Photo )
			{
				table.NotParsed( where, card.Photo, "No photo block matching the index card before the profile; not imported" );
				continue;
			}

			var remove = ( removedSections.GetValueOrDefault( card.Page ) ?? [] ).ToHashSet();
			var bio = Bio( body.Groups[ "body" ].Value, remove, where, table );
			if ( bio is null )
			{
				continue;
			}

			foreach ( var heading in remove )
			{
				table.NotParsed( where, heading, "Approved section removal matches no section heading" );
			}

			foreach ( var section in bio.Value.Sections )
			{
				var earlier = sections.FirstOrDefault( s => s.Section == section );
				if ( earlier.Pro is not null )
				{
					table.NotParsed( $"{where} \"{section.Heading}\"", section.Content, $"Word for word the same as {earlier.Pro}'s; kept in Bio" );
				}
				sections.Add( ( card.Name, section ) );
			}

			foreach ( var ( label, value ) in addedFacts.GetValueOrDefault( card.Page ) ?? [] )
			{
				if ( bio.Value.Facts.TryAdd( label, value ) )
				{
					table.Moved( where, $"{label}: {value}", "Not on the old page; added from Terry (2026-11-24)" );
				}
				else
				{
					table.NotParsed( where, $"{label}: {value}", "Terry's added fact is already on the old page; the page's value kept" );
				}
			}

			var markdown = bio.Value.Markdown;
			foreach ( var ( section, bullet ) in sheetBullets.GetValueOrDefault( card.Page ) ?? [] )
			{
				markdown = AddBullet( markdown, section, bullet, out var created );
				table.Moved( where, $"- {bullet}", created
					? $"Added under a new \"{section}\" section, from the club's Staff sheet (Terry, 2026-11-29)"
					: $"Added to \"{section}\", from the club's Staff sheet (Terry, 2026-11-29)" );
			}

			var profile = sheetProfile.GetValueOrDefault( card.Page );
			var row = new Pro
			{
				Slug = Slug( card.Page ),
				Name = nameFixes.GetValueOrDefault( card.Page ) ?? card.Name,
				Role = profile.Role,
				StartYear = profile.StartYear,
				Birthplace = bio.Value.Facts.GetValueOrDefault( "Birthplace" ),
				Resides = bio.Value.Facts.GetValueOrDefault( "Resides" ),
				Education = bio.Value.Facts.GetValueOrDefault( "Education" ),
				Bio = markdown,
				Sort = ++sort,
				Active = true
			};

			if ( profile.Role is not null || profile.StartYear is not null )
			{
				table.Moved( where, $"Role: {profile.Role}; Start Year: {profile.StartYear}", "From the club's Staff sheet (Terry, 2026-11-29)" );
			}
			db.Pros.Add( row );
			byPhoto.Add( card.Photo, row );
			table.Row( row.Sort, row.Slug, row.Name, row.Birthplace, row.Resides, row.Education, row.Bio );
			table.Moved( $"Pros/Index.cshtml \"{card.Name}\"", string.Join( "\n", highlights.Select( h => $"- {Parse.PlainText( h )}" ) ),
				"Not imported: the index card's highlights; one Bio per pro, whose Teaching Experience section the Pros page can show (Terry, 2026-11-23)" );
		}

		foreach ( var added in sheetPros )
		{
			var row = new Pro
			{
				Slug = added.Slug,
				Name = added.Name,
				StartYear = added.StartYear,
				Education = added.Education,
				Bio = added.Bio.ReplaceLineEndings( "\n" ).Trim(),
				Sort = ++sort,
				Active = true
			};
			db.Pros.Add( row );
			table.Row( row.Sort, row.Slug, row.Name, row.Birthplace, row.Resides, row.Education, row.Bio );
			table.Moved( "Staff sheet", added.Name, "No old-site page; added from the club's Staff sheet (Terry, 2026-11-29)" );
		}

		return byPhoto;
	}

	/// <returns>The Bio with "- {bullet}" after the last line of the section headed <paramref name="section"/>, or a new section at the end when there's none.</returns>
	private static string AddBullet( string markdown, string section, string bullet, out bool created )
	{
		var lines = markdown.Split( '\n' ).ToList();
		var start = lines.IndexOf( $"# {section}" );
		created = start < 0;

		if ( created )
		{
			return $"{markdown}\n\n# {section}\n\n- {bullet}";
		}

		var next = lines.FindIndex( start + 1, l => l.StartsWith( "# ", StringComparison.Ordinal ) );
		var end = next < 0 ? lines.Count : next;
		while ( end > start + 1 && string.IsNullOrWhiteSpace( lines[ end - 1 ] ) )
		{
			end--;
		}

		var afterList = lines[ end - 1 ].StartsWith( "- ", StringComparison.Ordinal );
		lines.InsertRange( end, afterList ? [ $"- {bullet}" ] : [ "", $"- {bullet}" ] );
		return string.Join( "\n", lines );
	}

	/// <param name="remove">Headings of sections to leave out; each one found is taken out of the set.</param>
	/// <returns>Null when part of the profile doesn't match a known block; the reason is reported. Facts are by label, for <see cref="FactFields"/> only; any other fact line becomes the Bio's first section.</returns>
	private static (string Markdown, List<Section> Sections, Dictionary<string, string> Facts)? Bio( string html, HashSet<string> remove, string where, TableReport table )
	{
		var facts = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );
		var blocks = new List<string>();
		var sections = new List<Section>();
		string? heading = null;
		var content = new List<string>();
		var position = 0;

		foreach ( Match block in BlockPattern().Matches( html ) )
		{
			var between = html[ position..block.Index ];
			position = block.Index + block.Length;
			if ( !string.IsNullOrWhiteSpace( between ) )
			{
				table.NotParsed( where, between.Trim(), "Not a fact line, section heading, list, paragraph or quote; pro not imported" );
				return null;
			}

			if ( block.Groups[ "fact" ].Success )
			{
				var fact = FactPattern().Match( Parse.PlainText( block.Groups[ "fact" ].Value ) );
				if ( !fact.Success || heading is not null )
				{
					table.NotParsed( where, block.Value, "Expected \"Label: value\" before the first section; pro not imported" );
					return null;
				}
				facts[ fact.Groups[ "label" ].Value ] = fact.Groups[ "value" ].Value;
			}
			else if ( block.Groups[ "heading" ].Success )
			{
				EndSection();
				heading = Parse.PlainText( block.Groups[ "heading" ].Value ).TrimEnd( ':' );
			}
			else if ( heading is null && !block.Groups[ "br" ].Success )
			{
				table.NotParsed( where, block.Value, "Content before the first section heading; pro not imported" );
				return null;
			}
			else if ( block.Groups[ "list" ].Success )
			{
				content.Add( string.Join( "\n", ItemPattern().Matches( block.Groups[ "list" ].Value ).Select( i => $"- {Markdown( i.Groups[ "text" ].Value, where, table )}" ) ) );
			}
			else if ( block.Groups[ "quote" ].Success )
			{
				content.Add( $"> {Markdown( block.Groups[ "quote" ].Value, where, table )}" );
			}
			else if ( block.Groups[ "para" ].Success )
			{
				content.Add( Markdown( block.Groups[ "para" ].Value, where, table ) );
			}
		}

		if ( !string.IsNullOrWhiteSpace( html[ position.. ] ) )
		{
			table.NotParsed( where, html[ position.. ].Trim(), "Not a fact line, section heading, list, paragraph or quote; pro not imported" );
			return null;
		}

		EndSection();

		var markdown = new StringBuilder();
		foreach ( var ( label, value ) in facts.Where( f => !FactFields.Contains( f.Key ) ).Reverse() )
		{
			blocks.InsertRange( 0, [ $"# {label}", value ] );
			table.Moved( where, $"{label}: {value}", "Moved into Bio as its own section; not a pro field (Terry, 2026-11-24)" );
		}
		markdown.AppendJoin( "\n\n", blocks );
		return ( markdown.ToString(), sections, facts.Where( f => FactFields.Contains( f.Key ) ).ToDictionary( StringComparer.OrdinalIgnoreCase ) );

		void EndSection()
		{
			if ( heading is null )
			{
				return;
			}
			var text = string.Join( "\n\n", content );
			if ( remove.Remove( heading ) )
			{
				table.Moved( $"{where} \"{heading}\"", text, "Not imported: removed until the club supplies it (club, 2026-11-16)" );
				content.Clear();
				return;
			}
			sections.Add( new Section( heading, text ) );
			blocks.Add( $"# {heading}" );
			blocks.AddRange( content );
			content.Clear();
		}
	}

	private static string Markdown( string html, string where, TableReport table )
	{
		var markdown = Parse.Markdown( html );
		if ( markdown.Removed.Count > 0 )
		{
			table.Guess( where, html, $"Stored as \"{markdown.Text}\" ({string.Join( ", ", markdown.Removed )} removed)" );
		}
		return markdown.Text;
	}

	/// <summary>"Butorac.Tim" gives "tim-butorac".</summary>
	private static string Slug( string page ) =>
		string.Join( "-", page.Split( '.' ).Reverse() ).ToLowerInvariant();

	[GeneratedRegex( @"<div class=""thumbnail"">\s*<img src=""~/img/pros/(?<photo>[^""]+)""[^>]*/>\s*<div class=""caption"">\s*<h3>(?<name>.*?)</h3>\s*<ul>(?<items>.*?)</ul>\s*<p class=""text-center""><a [^>]*asp-page=""/Pros/(?<page>[^""]+)"">", RegexOptions.Singleline )]
	private static partial Regex CardPattern();

	[GeneratedRegex( @"<li>(?<text>.*?)</li>", RegexOptions.Singleline )]
	private static partial Regex ItemPattern();

	[GeneratedRegex( @"<!--(?<text>.*?)-->", RegexOptions.Singleline )]
	private static partial Regex CommentPattern();

	[GeneratedRegex( @"<h1>(?<name>.*?)</h1>", RegexOptions.Singleline )]
	private static partial Regex HeadingPattern();

	[GeneratedRegex( @"<div class=""thumbnail pull-right"">\s*<img src=""~/img/pros/(?<photo>[^""]+)""[^>]*/>\s*</div>(?<body>.*)$", RegexOptions.Singleline )]
	private static partial Regex BodyPattern();

	[GeneratedRegex( @"<div>(?<fact>.*?)</div>|(?<br><br\s*/?>)|<p>\s*<b>(?<heading>[^<]*)</b>\s*</p>|<ul>(?<list>.*?)</ul>|<blockquote>\s*<p>(?<quote>.*?)</p>\s*</blockquote>|<p>(?<para>.*?)</p>", RegexOptions.Singleline )]
	private static partial Regex BlockPattern();

	[GeneratedRegex( @"^(?<label>[^:]+):\s*(?<value>.+)$" )]
	private static partial Regex FactPattern();
}
