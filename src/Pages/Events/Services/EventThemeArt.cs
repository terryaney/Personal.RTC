using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Html;

namespace Rtc.Web.Pages.Events;

/// <summary>The drawn art of the event themes (<c>Prototypes/event-themes.html</c>), as inline SVG for the band, the Coming Up tile's date and What's New's rule.</summary>
public static class EventThemeArt
{
	private static int ids;

	private static readonly HtmlString Empty = new( "" );

	/// <returns>The theme's CSS name: <c>rtc-theme-{slug}</c>, <c>rtc-ball--{slug}</c>, <c>th-rule--{slug}</c>; empty for None.</returns>
	public static string Slug( EventTheme theme ) => theme switch
	{
		EventTheme.IceCream => "icecream",
		EventTheme.FourthOfJuly => "fourth",
		EventTheme.Halloween => "halloween",
		EventTheme.LadiesNightOut => "ladies",
		EventTheme.Christmas => "christmas",
		_ => ""
	};

	/// <returns>What hangs across the top of the band, before its container: Ice Cream's drips, Ladies Night Out's garland.</returns>
	public static HtmlString BandTop( EventTheme theme ) => theme switch
	{
		EventTheme.IceCream => Html( DripStrip( "th-drips", "#13a0ad", "#0e7d88" ) ),
		EventTheme.LadiesNightOut => Garland,
		EventTheme.Christmas => Html( ChristmasGarland() ),
		_ => Empty
	};

	/// <returns>What flies in the band's container: Halloween's bats.</returns>
	public static HtmlString BandContainer( EventTheme theme ) => theme == EventTheme.Halloween ? Bats : Empty;

	/// <returns>What sits on the photo's corner: the cone, the burst, the web, the balloons.</returns>
	public static HtmlString Photo( EventTheme theme ) => theme switch
	{
		EventTheme.IceCream => Html( Cone() ),
		EventTheme.FourthOfJuly => Html( BandBurst( "th-burst--big" ) ),
		EventTheme.Halloween => Web,
		EventTheme.LadiesNightOut => Html( Balloons() ),
		EventTheme.Christmas => ChristmasSleigh,
		_ => Empty
	};

	/// <returns>Fourth of July's brush strokes and small burst behind the title.</returns>
	public static HtmlString TitleBehind { get; } = Html( Brush + BandBurst( "th-burst--small" ) );

	public static HtmlString Pumpkin { get; } = Html( PumpkinSvg );

	private static readonly HashSet<(string Slug, int Year)> UglySweaterYears = [ ( "christmas-tennis-party", 2026 ) ];

	private static bool IsUglySweater( EventTheme theme, string slug, int year ) => theme == EventTheme.Christmas && UglySweaterYears.Contains( ( slug, year ) );

	/// <returns>The art over the band's date: the tree, or the sweater in an ugly sweater year; empty for other themes.</returns>
	public static HtmlString DateArt( EventTheme theme, string slug, int year ) =>
		IsUglySweater( theme, slug, year ) ? ChristmasDateSweater
		: theme == EventTheme.Christmas ? ChristmasDateTree
		: Empty;

	/// <returns>The art under a tile's date; empty for Halloween, whose swatch is CSS.</returns>
	public static HtmlString BallArt( EventTheme theme, string slug, int year ) => IsUglySweater( theme, slug, year ) ? ChristmasBallSweater : BallArt( theme );

	private static HtmlString BallArt( EventTheme theme ) => theme switch
	{
		EventTheme.IceCream => Html( $"""<svg viewBox="-6 -12 112 128" aria-hidden="true">{ScoopArt()}</svg>""" ),
		EventTheme.FourthOfJuly => Html( $"""<svg viewBox="-60 -60 120 120" aria-hidden="true">{Burst( 20, 44, [ 52, 47 ], [ "#d42a2a", "#2453d6" ], 3, 5 )}<circle r="41" fill="#0b1a3a"/><circle r="37" fill="none" stroke="#fff" stroke-opacity=".5" stroke-width="1.2"/></svg>""" ),
		EventTheme.LadiesNightOut => Html( $"""<svg viewBox="0 0 100 134" aria-hidden="true">{BalloonArt( 50, 50, 44, 48, "#d1267a", "#ec4f97", "#a81a60", NextId( "bal" ), 7 )}<path d="M50 105C43 113 57 120 50 134" fill="none" stroke="#fff" stroke-width="1.6"/></svg>""" ),
		EventTheme.Christmas => ChristmasStocking,
		_ => Empty
	};

	/// <returns>The rule over What's New's date: a drip strip, a garland, or an empty span CSS paints.</returns>
	public static HtmlString Rule( EventTheme theme, string extra = "" ) => theme switch
	{
		EventTheme.IceCream => Html( $"""<span class="th-rule th-rule--icecream {extra}" aria-hidden="true">{DripStrip( "", "#13a0ad", "#0e7d88" )}</span>""" ),
		EventTheme.LadiesNightOut => Html( $"""<span class="th-rule th-rule--ladies {extra}" aria-hidden="true">{MiniGarland}</span>""" ),
		EventTheme.Christmas => Html( $"""<span class="th-rule th-rule--christmas {extra}" aria-hidden="true">{ChristmasLights( "", .4 )}</span>""" ),
		EventTheme.None => Empty,
		_ => Html( $"""<span class="th-rule th-rule--{Slug( theme )} {extra}" aria-hidden="true"></span>""" )
	};

	/// <returns>The rule as its own line over an event's title in a tile or album.</returns>
	public static HtmlString TitleRule( EventTheme theme ) => Rule( theme, "th-rule--title" );

	/// <returns>The small drawing before an event's title: a cone, a firework, a jack-o'-lantern, two clinking glasses.</returns>
	public static HtmlString Icon( EventTheme theme ) => theme switch
	{
		EventTheme.IceCream => Html( ConeIcon() ),
		EventTheme.FourthOfJuly => FireworkIcon,
		EventTheme.Halloween => PumpkinIcon,
		EventTheme.LadiesNightOut => GlassesIcon,
		EventTheme.Christmas => ChristmasTreeIcon,
		_ => Empty
	};

	/// <returns><see cref="Icon"/>, or a tennis ball for an event with no theme.</returns>
	public static HtmlString IconOrBall( EventTheme theme ) => theme == EventTheme.None ? BallIcon : Icon( theme );

	private static readonly HtmlString BallIcon = Html( """<svg class="th-icon th-icon--ball" viewBox="0 0 24 24" aria-hidden="true" focusable="false"><circle cx="12" cy="12" r="10.6" fill="#d8f13a" stroke="#0b1a3a" stroke-width="1.4"/><path d="M4.3 4.9c3.7 3.9 3.7 10.3 0 14.2M19.7 4.9c-3.7 3.9-3.7 10.3 0 14.2" fill="none" stroke="#0b1a3a" stroke-width="1.4"/></svg>""" );

	private const string IconScoop = "M5 19C4 9 11 3 20 3C29 3 36 9 35 19C35 22 33 22 32 24C31 28 27 28 27 24C27 22 25 22 24 23C23 25 23 30 20 30C17 30 17 25 16 23C15 22 13 22 12 24C11 27 8 27 8 24C8 22 5 22 5 19Z";

	private static string ConeIcon()
	{
		var id = NextId( "icone" );

		return $"""
			<svg class="th-icon" viewBox="0 0 40 48" aria-hidden="true" focusable="false"><defs><clipPath id="{id}"><path d="M9 21H31L20 46Z"/></clipPath></defs>
			<path d="M9 21H31L20 46Z" fill="#f0b85a"/>
			<path clip-path="url(#{id})" d="M4 20l24 28M12 20l24 28M20 20l24 28M36 20l-24 28M28 20l-24 28M20 20l-24 28" stroke="#c98a36" stroke-width="2.2"/>
			<path d="M9 21H31L20 46Z" fill="none" stroke="#b97425" stroke-width="2" stroke-linejoin="round"/>
			<path d="{IconScoop}" fill="#9e1f53" transform="translate(0 2)"/><path d="{IconScoop}" fill="#c42d6b"/>
			<path d="M10 12C12 9 15 7 18 6.5" fill="none" stroke="#fff" stroke-opacity=".55" stroke-width="2.6" stroke-linecap="round"/>
			<g stroke-width="2.4" stroke-linecap="round"><path d="M12 17l2-3" stroke="#f7d154"/><path d="M22 11h3" stroke="#13a0ad"/><path d="M28 16l1.5 2.5" stroke="#fff"/><path d="M18 18l1-2.6" stroke="#13a0ad"/></g>
			<g transform="translate(31 6) rotate(20)"><circle r="5.5" fill="#d8f13a" stroke="#b6cc22" stroke-width="1.2"/><path d="M-3.4 -4C-1.4 -1.8 -1.4 1.8 -3.4 4" fill="none" stroke="#fff" stroke-width="1.4" stroke-linecap="round"/></g></svg>
			""";
	}

	private static readonly HtmlString FireworkIcon = Html( BuildFireworkIcon() );

	private static string BuildFireworkIcon()
	{
		var rays = new StringBuilder();
		var star = new StringBuilder();

		for ( var i = 0; i < 12; i++ )
		{
			var angle = i / 12.0 * Math.PI * 2 - Math.PI / 2;
			var reach = i % 2 == 1 ? 16 : 21;
			rays.Append( $"""<line x1="{N( Math.Cos( angle ) * 9.5 )}" y1="{N( Math.Sin( angle ) * 9.5 )}" x2="{N( Math.Cos( angle ) * reach )}" y2="{N( Math.Sin( angle ) * reach )}" stroke="{( i % 2 == 1 ? "#2453d6" : "#d42a2a" )}"/>""" );
		}

		for ( var i = 0; i < 10; i++ )
		{
			var angle = i / 10.0 * Math.PI * 2 - Math.PI / 2;
			var radius = i % 2 == 1 ? 3.2 : 7.4;
			star.Append( $"{( i == 0 ? "M" : "L" )}{N( Math.Cos( angle ) * radius )} {N( Math.Sin( angle ) * radius )}" );
		}

		return $"""<svg class="th-icon" viewBox="-24 -24 48 48" aria-hidden="true" focusable="false"><g stroke-width="3.6" stroke-linecap="round">{rays}</g><path d="{star}Z" fill="#0b1a3a" stroke="#0b1a3a" stroke-linejoin="round"/></svg>""";
	}

	private static readonly HtmlString PumpkinIcon = Html( """
		<svg class="th-icon" viewBox="0 0 48 44" aria-hidden="true" focusable="false"><g stroke="#1a1714" stroke-width="2.1" stroke-linejoin="round">
		<path d="M22 11C21 6 23 2.5 28 1.5C30.5 1 31.5 3.5 29.5 4.8C27 6 26 8 26.5 11Z" fill="#3a4a1c"/>
		<ellipse cx="15" cy="27" rx="12.5" ry="14.5" fill="#e8600c"/><ellipse cx="33" cy="27" rx="12.5" ry="14.5" fill="#e8600c"/>
		<ellipse cx="24" cy="27" rx="9.5" ry="15.5" fill="#ff7a1a"/></g>
		<g fill="#1a1714"><path d="M10 21L20 25.5L12.5 29Z"/><path d="M38 21L28 25.5L35.5 29Z"/><path d="M24 27.5L21.5 31.5H26.5Z"/>
		<path d="M9 32.5L13 35L16 33L19.5 36L22 34L24 36.5L26 34L28.5 36L32 33L35 35L39 32.5C36 41.5 12 41.5 9 32.5Z"/></g>
		<path d="M17 15.5C18.5 13.8 20.5 13 22 13" fill="none" stroke="#fff" stroke-opacity=".45" stroke-width="2" stroke-linecap="round"/></svg>
		""" );

	private const string IconGlass = """<path d="M-7.5 0C-7.5 10.5 -4.3 15 0 15C4.3 15 7.5 10.5 7.5 0Z" fill="#ffe4f1"/><path d="M-7.1 5C-6.5 11 -3.8 15 0 15C3.8 15 6.5 11 7.1 5Z" fill="#ec4f97"/><path d="M-4.6 2.5V6" stroke="#fff" stroke-opacity=".8" stroke-width="1.8"/><path d="M-7.5 0C-7.5 10.5 -4.3 15 0 15C4.3 15 7.5 10.5 7.5 0ZM0 15V26M-5.5 26H5.5" fill="none"/>""";

	private static readonly HtmlString GlassesIcon = Html( $"""
		<svg class="th-icon" viewBox="0 0 48 44" aria-hidden="true" focusable="false"><g stroke="#a81a60" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round">
		<g transform="translate(16.6 11) rotate(20)">{IconGlass}</g><g transform="translate(31.4 11) rotate(-20)">{IconGlass}</g></g>
		<path d="M24 1.5V5.5M18 3L20.5 6.5M30 3L27.5 6.5" stroke="#5fae1c" stroke-width="2.4" stroke-linecap="round"/></svg>
		""" );

	private const string ChristmasTree = """
		<path d="M20 49h8v9h-8z" fill="#845539"/>
		<path d="M24 10c3 8 6 13 12 18l-5 1c3 5 6 9 11 12l-6 1 9 10c-14 3-28 3-42 0l9-10-6-1c5-3 8-7 11-12l-5-1c6-5 9-10 12-18Z" fill="#167247" stroke="#12442d" stroke-width="1.5" stroke-linejoin="round"/>
		<path d="M13 38q12 4 22-4M9 49q14 5 30-3M17 26q8 2 14-3" fill="none" stroke="#fce9b1" stroke-width="1.4" stroke-linecap="round"/>
		<path d="m24 1 2 4 5 .5-3.5 3 .8 4.5-4.3-2.4-4.3 2.4.8-4.5L17 5.5l5-.5z" fill="#ffc448" stroke="#a85b16" stroke-width=".65" stroke-linejoin="round"/>
		<circle cx="20" cy="23" r="2.6" fill="#f12a37" stroke="#a80e21" stroke-width=".7"/>
		<circle cx="34" cy="44" r="3.2" fill="#f12a37" stroke="#a80e21" stroke-width=".7"/>
		<circle cx="14" cy="46" r="3.3" fill="#d2ea4c" stroke="#537129" stroke-width=".7"/>
		<path d="M12.8 43.3q2.5 2.2.2 5.2" fill="none" stroke="#fff9e7" stroke-width=".75"/>
		""";

	private static readonly HtmlString ChristmasTreeIcon = Html( $"""
		<svg class="th-icon" viewBox="0 0 48 60" aria-hidden="true" focusable="false">{ChristmasTree}</svg>
		""" );

	private static readonly HtmlString ChristmasDateSweater = Html( """
		<svg class="th-christmas-tree th-christmas-sweater" viewBox="0 0 64 63" aria-hidden="true" focusable="false">
			<g fill="#167247" stroke="#12442d" stroke-width="1.2" stroke-linejoin="round">
				<path d="M17 11L6 17L2 48H12L16 28Z"/><path d="M47 11L58 17L62 48H52L48 28Z"/>
				<path d="M17 10L25 8C28 12 36 12 39 8L47 10L48 57H16Z"/>
			</g>
			<path d="M2.5 44H12.8L12 48H2ZM61.5 44H51.2L52 48H62Z" fill="#c9152d"/>
			<path d="M17 16H47V24H17Z" fill="#fff4e4"/>
			<path d="M17 16H47M17 24H47" stroke="#c9152d" stroke-width="1.1"/>
			<path d="M20 17.5l2.5 2.5-2.5 2.5-2.5-2.5zM28 17.5l2.5 2.5-2.5 2.5-2.5-2.5zM36 17.5l2.5 2.5-2.5 2.5-2.5-2.5zM44 17.5l2.5 2.5-2.5 2.5-2.5-2.5z" fill="#c9152d"/>
			<g fill="#167247"><circle cx="24" cy="20" r=".9"/><circle cx="32" cy="20" r=".9"/><circle cx="40" cy="20" r=".9"/></g>
			<path d="M32 30.5v13M26.4 33.75l11.2 6.5M26.4 40.25l11.2-6.5M30.5 31.5l1.5 1.5 1.5-1.5M30.5 42.5l1.5-1.5 1.5 1.5" fill="none" stroke="#fff" stroke-width="1.5" stroke-linecap="round"/>
			<g fill="#fff"><circle cx="21" cy="29" r="1"/><circle cx="43" cy="29" r="1"/><circle cx="20.5" cy="45" r="1"/><circle cx="43.5" cy="45" r="1"/><circle cx="8" cy="30" r="1"/><circle cx="56" cy="30" r="1"/></g>
			<circle cx="22" cy="37" r="2" fill="#f12a37" stroke="#a80e21" stroke-width=".6"/><circle cx="42" cy="37" r="2" fill="#ffc448" stroke="#a85b16" stroke-width=".6"/>
			<path d="M16.1 51H47.9L48 57H16Z" fill="#c9152d" stroke="#8c1324" stroke-width="1.1" stroke-linejoin="round"/>
			<path d="M20 51.5v5M24 51.5v5M28 51.5v5M32 51.5v5M36 51.5v5M40 51.5v5M44 51.5v5" stroke="#8c1324" stroke-width=".8"/>
			<path d="M25 8C28 12 36 12 39 8" fill="none" stroke="#c9152d" stroke-width="2.6" stroke-linecap="round"/>
			<path d="M5 3v6m-3-3h6M59 2v6m-3-3h6" fill="none" stroke="#d79021" stroke-width="1.5" stroke-linecap="round"/>
		</svg>
		""" );

	private static readonly HtmlString ChristmasBallSweater = Html( """
		<svg class="th-ball-sweater" viewBox="0 0 100 140" aria-hidden="true" focusable="false">
			<g fill="#167247" stroke="#12442d" stroke-width="2" stroke-linejoin="round">
				<path d="M26 14L10 24L5 79H19L24 52Z"/><path d="M74 14L90 24L95 79H81L76 52Z"/>
				<path d="M26 13L38 9C42 16 58 16 62 9L74 13L75 99H25Z"/>
			</g>
			<path d="M5.7 71H20.5L19 79H5ZM94.3 71H79.5L81 79H95Z" fill="#c9152d"/>
			<path d="M25.9 17H74.1L74.5 41H25.5Z" fill="#fff4e4"/>
			<path d="M25.5 41H74.5" stroke="#c9152d" stroke-width="2"/>
			<path d="M31 25l3 3-3 3-3-3zM69 25l3 3-3 3-3-3z" fill="#c9152d"/>
			<path d="M27 44L31 48L35 44L39 48L43 44L47 48L51 44L55 48L59 44L63 48L67 44L71 48L74 45" fill="none" stroke="#fff4e4" stroke-width="2" stroke-linejoin="round"/>
			<g fill="#fff"><circle cx="14" cy="44" r="1.8"/><circle cx="12" cy="60" r="1.8"/><circle cx="86" cy="44" r="1.8"/><circle cx="88" cy="60" r="1.8"/></g>
			<path d="M33 78l3.5 3.5-3.5 3.5-3.5-3.5zM45 78l3.5 3.5-3.5 3.5-3.5-3.5zM57 78l3.5 3.5-3.5 3.5-3.5-3.5zM69 78l3.5 3.5-3.5 3.5-3.5-3.5z" fill="#fff4e4"/>
			<path d="M25.1 88H74.9L75 99H25Z" fill="#c9152d" stroke="#8c1324" stroke-width="2" stroke-linejoin="round"/>
			<path d="M30 89v9M36 89v9M42 89v9M48 89v9M54 89v9M60 89v9M66 89v9M72 89v9" stroke="#8c1324" stroke-width="1.2"/>
			<path d="M38 9C42 16 58 16 62 9" fill="none" stroke="#c9152d" stroke-width="4" stroke-linecap="round"/>
		</svg>
		""" );

	private static HtmlString ChristmasDateTree { get; } = Html( $"""
		<svg class="th-christmas-tree" viewBox="0 0 64 63" aria-hidden="true" focusable="false">
			<ellipse cx="32" cy="58" rx="29" ry="4" fill="#f5e6cb" />
			<g transform="translate(8 0)">{ChristmasTree}</g>
			<path d="M4 23v6m-3-3h6m52 10v8m-4-4h8" fill="none" stroke="#d79021" stroke-width="1.5" stroke-linecap="round"/>
		</svg>
		""" );

	private const string Reindeer = """
		<path d="M10 21C11 15 18 12.5 27 13C33 13.5 38 12 41 8.5L44 3.5C45 2 47 1.5 48.5 2L55 4C57 4.6 57.6 6.6 56 7.2L50 8.2C48 9 46.5 11 45.5 14C44.5 17 43 20 40 22L46 24.5L51 23L52 24.6L46.5 27.2L38.5 25L35.5 26L39.5 30L45 32.5L44.6 34.2L37.5 32L30.5 26.8C26 27.4 21 27 17 25.5L8.5 31L1.2 32.2L.8 30.4L7 28.6L12.5 24.5C10.5 24.4 9.6 23 10 21ZM10.5 18.5L5.5 16.2L7 20ZM45.5 3.6L41 2.2L43.6 5.4Z"/>
		<path d="M46.5 2.5C45 -2 42 -4 38 -5M43.2 -2.4L42.4 -7.2M40.2 -4.3L37.6 -8.2M48.4 2C49.4 -2 48.6 -5 46.6 -8.2M48.7 -2.6L51.8 -5.8" fill="none" stroke="#000" stroke-width="1.6" stroke-linecap="round"/>
		""";

	private static readonly HtmlString ChristmasSleigh = Html( $"""
		<svg class="th-christmas-sleigh" viewBox="0 -4 262 112" aria-hidden="true" focusable="false">
			<g fill="#000">
				<path d="M60 66C92 70 112 56 132 49S170 34 192 28S228 14 244 11" fill="none" stroke="#000" stroke-width="1.1" stroke-linecap="round"/>
				<g transform="translate(2 56) rotate(-12 34 26)">
					<path d="M3 22C-1 15 2 6 9 5C13 4.5 16 6.5 15.5 9.5C19 12 20 17 18.5 22Z"/>
					<path d="M20 22C19 14 22 10 27 9.5L29 9C26 7.5 25.5 3.5 28.5 2C31.5 .6 34.6 2.6 34.4 6L35 9.4C38 10 40 12 41 14L50 17.5L49.4 20.4L39.6 18.4L38 22Z"/>
					<path d="M26.4 3.6C24 .6 20.4 -.6 17.4 .4C19.2 -2.8 24 -4 28 -2C31.4 -.4 33.4 1.2 34.6 3.2Z"/>
					<circle cx="16.6" cy=".8" r="2.1"/>
					<path d="M4 21H59C62 21 63 18 64.5 15.5C66.5 12.2 71 12.4 71.6 15.8C72 18.4 69.6 20.2 67.6 19C66.4 18.2 67 16.4 68.4 16.8C67 15.6 65.6 17.4 65 20C63.4 28 58.6 34 50.6 34H19C10 34 4.6 29 4 21Z"/>
					<path d="M13 33H16.4V40H13ZM46 33H49.4V40H46ZM2 39.4H60C64 39.4 66.4 37 66.6 34L69.4 34.6C69.2 39.6 65.4 43 60 43H2C-.6 43 -1.4 40 .4 38.4L2.2 39.3Z"/>
				</g>
				<g transform="translate(70 46) rotate(-11 29 17)">{Reindeer}</g>
				<g transform="translate(132 27) rotate(-13 29 17)">{Reindeer}</g>
				<g transform="translate(194 8) rotate(-15 29 17)">{Reindeer}</g>
			</g>
		</svg>
		""" );

	private static readonly HtmlString ChristmasStocking = Html( """
		<svg viewBox="0 0 100 140" aria-hidden="true" focusable="false">
			<path d="M16 30H80V86C80 96 84 102 92 108C99 114 99 128 89 134C81 139 70 137 60 131L30 113C18 106 16 98 16 86Z" fill="#c9152d" stroke="#8c1324" stroke-width="2.4" stroke-linejoin="round"/>
			<path d="M22 92C22 100 26 105 34 109L52 120M66 40V82" fill="none" stroke="#e8394b" stroke-width="3" stroke-linecap="round" stroke-opacity=".7"/>
			<path d="M60 131C68 125 82 124 90 132" fill="none" stroke="#fff4e4" stroke-width="7" stroke-linecap="round"/>
			<path d="M10 10C10 5 14 3 18 4C21 1 26 1 29 4C32 1 38 1 41 4C44 1 50 1 53 4C56 1 62 1 65 4C68 1 74 1 77 4C82 3 87 5 87 10V30C87 35 83 37 79 36C76 39 70 39 67 36C64 39 58 39 55 36C52 39 46 39 43 36C40 39 34 39 31 36C28 39 22 39 19 36C14 37 10 35 10 30Z" fill="#fff8ee" stroke="#d8c6ac" stroke-width="1.6" stroke-linejoin="round"/>
			<path d="M87 9C94 6 99 11 96 17" fill="none" stroke="#d8c6ac" stroke-width="2.4" stroke-linecap="round"/>
		</svg>
		""" );

	private static string ChristmasGarland()
	{
		const double swagWidth = 300, sag = 44, top = 8;
		const int swags = 16;
		var id = NextId( "garland" );
		var random = new Random( 1225 );
		double Sag( double x ) => top + sag * Math.Sin( Math.PI * x / swagWidth );

		var tufts = new StringBuilder();
		string[] colors = [ "#123f26", "#1d5e36", "#3d8a4c" ];

		for ( var layer = 0; layer < colors.Length; layer++ )
		{
			var needles = new StringBuilder();
			for ( var k = -4; k <= 4; k++ )
			{
				var angle = ( 90 + k * 21 + random.Next( -6, 7 ) ) * Math.PI / 180;
				var length = 8 + random.NextDouble() * 5;
				needles.Append( $"M0 0l{N( Math.Cos( angle ) * length )} {N( Math.Sin( angle ) * length )}" );
			}
			tufts.Append( $"""<path id="{id}t{layer}" d="{needles}" fill="none" stroke="{colors[ layer ]}" stroke-width="1.7" stroke-linecap="round"/>""" );
		}

		var swag = new StringBuilder();
		for ( var layer = 0; layer < colors.Length; layer++ )
		{
			for ( var x = -4.0; x <= swagWidth + 4; x += 4.5 )
			{
				if ( layer == 2 && random.NextDouble() < .45 )
				{
					continue;
				}
				var thickness = 5 + 5 * Math.Sin( Math.PI * Math.Clamp( x, 0, swagWidth ) / swagWidth );
				var y = Sag( x ) + ( random.NextDouble() * 2 - 1 ) * thickness - layer * 1.5;
				swag.Append( $"""<use href="#{id}t{layer}" transform="translate({N( x )} {N( y )}) rotate({random.Next( 0, 360 )})"/>""" );
			}
		}

		var body = new StringBuilder();
		for ( var i = 0; i < swags; i++ )
		{
			var lights = new StringBuilder();
			for ( var k = 0; k < 7; k++ )
			{
				var x = 22 + k * 43 + random.Next( -6, 7 );
				var y = Sag( x ) + random.Next( -5, 6 );
				var delay = ( ( i * 7 + k ) * .73 ) % 2.4;
				lights.Append( $"""<g class="th-twinkle" style="animation-delay:-{N( delay )}s"><circle cx="{x}" cy="{N( y )}" r="6" fill="#ffd36b" fill-opacity=".35"/><circle cx="{x}" cy="{N( y )}" r="2.4" fill="#fff1c4"/></g>""" );
			}
			body.Append( $"""
				<g transform="translate({N( i * swagWidth )} 0)"><g class="th-garland-swag" style="animation-delay:-{N( i * 1.7 % 6 )}s">
					<use href="#{id}s"/>{lights}
					<g transform="translate(150 {N( Sag( 150 ) + 4 )})"><circle cx="-5" cy="2" r="4.2" fill="#c9152d"/><circle cx="4" cy="3.5" r="4.2" fill="#b01026"/><circle cx="0" cy="-4" r="4.2" fill="#de2236"/><circle cx="-1.4" cy="-5.4" r="1.2" fill="#fff" fill-opacity=".7"/></g>
				</g></g>
				""" );
		}

		for ( var i = 0; i <= swags; i++ )
		{
			body.Append( $"""<use href="#{id}b" x="{N( i * swagWidth )}"/>""" );
		}

		return $"""
			<svg class="th-christmas-garland" viewBox="0 0 {N( swags * swagWidth )} 92" preserveAspectRatio="xMidYMin slice" aria-hidden="true" focusable="false">
				<defs>
					{tufts}
					<g id="{id}s">{swag}</g>
					<g id="{id}b">
						<path d="M-2 10L-11 32L-6 29.5L-3.5 35L2.5 12ZM2 10L10 31L4.6 29L3 34.5L-1.5 12Z" fill="#a80f24"/>
						<path d="M0 9C-8 -1-23-3-23 7C-23 15-9 15 0 9ZM0 9C8 -1 23-3 23 7C23 15 9 15 0 9Z" fill="#c9152d"/>
						<path d="M-2 9C-8 4-16 2-18 6M2 9C8 4 16 2 18 6" fill="none" stroke="#8c1324" stroke-width="1.6" stroke-linecap="round"/>
						<ellipse cy="9.5" rx="4.6" ry="5.2" fill="#a80f24"/>
						<path d="M-17 2C-14 0-11 0-9 1.5" fill="none" stroke="#fff" stroke-opacity=".45" stroke-width="1.4" stroke-linecap="round"/>
					</g>
				</defs>
				{body}
			</svg>
			""";
	}

	private static string ChristmasLights( string cssClass, double scale = 1 )
	{
		var id = NextId( "lights" );

		return $"""
			<svg class="{cssClass}" width="100%" height="100%" aria-hidden="true" focusable="false">
				<defs>
					<pattern id="{id}" width="132" height="36" patternUnits="userSpaceOnUse" patternTransform="scale({N( scale )})">
						<path d="M0 5C34 5 33 19 66 19S99 5 132 5" fill="none" stroke="#16573a" stroke-width="1.8"/>
						<path d="M20 7v5m28 4v5m36-5v5m27-13v5" stroke="#16573a" stroke-width="2.5"/>
						<path d="M20 11c4 0 5 6 3 9s-6 2-7-1 0-8 4-8Zm91 1c4 0 5 6 3 9s-6 2-7-1 0-8 4-8Z" fill="#df1b2e"/>
						<path d="M48 20c4 0 5 6 3 9s-6 2-7-1 0-8 4-8Z" fill="#f4b732" stroke="#aa681a" stroke-width=".8"/>
						<path d="M84 20c4 0 5 6 3 9s-6 2-7-1 0-8 4-8Z" fill="#218255"/>
						<path d="m18 15-.8 2m29 7-.8 2m36-2-.8 2m27-10-.8 2" stroke="#fff9df" stroke-width="1.2" stroke-linecap="round"/>
					</pattern>
				</defs>
				<rect width="100%" height="100%" fill="url(#{id})"/>
			</svg>
			""";
	}

	private static HtmlString Html( string markup ) => new( markup );

	private static string NextId( string prefix ) => $"{prefix}{Interlocked.Increment( ref ids )}";

	/// <summary>One decimal, no trailing zero, never "-0".</summary>
	private static string N( double value ) => ( Math.Round( value, 1, MidpointRounding.AwayFromZero ) + 0.0 ).ToString( "0.#", CultureInfo.InvariantCulture );

	private static readonly ( double Cx, double W, double L )[] Drips =
	[
		( 22, 14, 46 ), ( 46, 24, 25 ), ( 70, 9, 30 ), ( 108, 18, 58 ), ( 136, 28, 24 ), ( 160, 11, 37 ), ( 186, 22, 23 ), ( 206, 9, 27 ), ( 228, 8, 34 )
	];

	private static string DripStrip( string cssClass, string color, string shade )
	{
		const double tileWidth = 240, height = 64, top = 15, viewWidth = 2400;
		var id = NextId( "drip" );
		var path = new StringBuilder( $"M0 0H{N( tileWidth )}V{N( top )}H0Z" );
		var shine = new StringBuilder();

		foreach ( var ( cx, w, length ) in Drips )
		{
			double x1 = cx - w / 2, x2 = cx + w / 2, r = w / 2, k = Math.Min( 9, w * .7 );

			if ( length - r < top + k )
			{
				path.Append( $"M{N( x1 - k )} {N( top )}C{N( x1 )} {N( top )} {N( x1 )} {N( length )} {N( cx )} {N( length )}C{N( x2 )} {N( length )} {N( x2 )} {N( top )} {N( x2 + k )} {N( top )}Z" );
			}
			else
			{
				path.Append( $"M{N( x1 - k )} {N( top )}Q{N( x1 )} {N( top )} {N( x1 )} {N( top + k )}V{N( length - r )}A{N( r )} {N( r )} 0 0 0 {N( x2 )} {N( length - r )}V{N( top + k )}Q{N( x2 )} {N( top )} {N( x2 + k )} {N( top )}Z" );
			}

			if ( w is >= 10 and < 20 && length > 30 )
			{
				shine.Append( $"""<ellipse cx="{N( cx - w * .18 )}" cy="{N( length - w / 2 - 5 )}" rx="{N( w * .12 )}" ry="{N( w * .3 )}" fill="#fff" fill-opacity=".45"/>""" );
			}
		}

		var d = path.ToString();

		return $"""<svg class="{cssClass}" viewBox="0 0 {N( viewWidth )} {N( height )}" preserveAspectRatio="xMinYMin slice" aria-hidden="true" focusable="false"><defs><pattern id="{id}" width="{N( tileWidth )}" height="{N( height )}" patternUnits="userSpaceOnUse"><path fill="{shade}" transform="translate(0 3)" d="{d}"/><path fill="{color}" d="{d}"/>{shine}</pattern></defs><rect width="{N( viewWidth )}" height="{N( height )}" fill="url(#{id})"/></svg>""";
	}

	private static string Burst( int count, double r0, double[] r1, string[] colors, double width, double gap = 7 )
	{
		var s = new StringBuilder();

		for ( var i = 0; i < count; i++ )
		{
			var angle = i / (double) count * Math.PI * 2 - Math.PI / 2;
			var color = colors[ i % colors.Length ];
			var reach = r1[ i % r1.Length ];
			string X( double radius ) => N( Math.Cos( angle ) * radius );
			string Y( double radius ) => N( Math.Sin( angle ) * radius );

			s.Append( $"""<line x1="{X( r0 )}" y1="{Y( r0 )}" x2="{X( reach )}" y2="{Y( reach )}" stroke="{color}"/><circle cx="{X( reach + gap )}" cy="{Y( reach + gap )}" r="{N( width * .62 )}" fill="{color}"/>""" );
		}

		return $"""<g stroke-width="{N( width )}" stroke-linecap="round">{s}</g>""";
	}

	private static string BandBurst( string cssClass ) =>
		$"""<svg class="th-burst {cssClass}" viewBox="-60 -60 120 120" aria-hidden="true" focusable="false">{Burst( 18, 14, [ 44, 32 ], [ "#ff5a5a", "#ffffff", "#6f9bff" ], 3.2 )}<circle r="3.5" fill="#fff"/></svg>""";

	private const string Brush = """
		<svg class="th-brush" viewBox="0 0 640 200" preserveAspectRatio="none" aria-hidden="true" focusable="false">
		<path fill="#d42a2a" d="M18 22L40 12L120 18L300 6L520 15L612 8L630 22L604 31L636 41L598 51L630 63L590 75L612 89L480 97L300 92L120 101L30 96L48 86L8 78L36 66L4 54L30 44L6 33Z"/>
		<path fill="#2453d6" d="M24 102L80 94L260 103L470 92L620 99L636 113L606 124L640 138L600 150L628 164L580 176L602 190L420 186L220 193L40 185L60 172L10 162L44 150L2 138L34 126L8 113Z"/>
		<path fill="none" stroke="#0b1a3a" stroke-opacity=".55" stroke-width="2.2" d="M470 36H640M520 66H640M0 58H92M560 82H640M0 136H118M0 168H70M500 158H640M540 128H640"/>
		</svg>
		""";

	private const string BatShape = "M46 14L43 5L48 10Q50 9 52 10L57 5L54 14Q62 10 72 8Q84 5 98 2Q92 12 94 22Q86 16 80 24Q74 16 66 26Q62 20 56 24Q53 33 50 36Q47 33 44 24Q38 20 34 26Q26 16 20 24Q14 16 6 22Q8 12 2 2Q16 5 28 8Q38 10 46 14Z";

	private static readonly HtmlString Bats = Html( $"""
		<svg class="th-bats" viewBox="0 0 160 70" aria-hidden="true" focusable="false"><g fill="#1a1714">
		<path d="{BatShape}" transform="translate(66 4) scale(.78)"/><path d="{BatShape}" transform="translate(10 30) rotate(-10) scale(.5)"/>
		<path d="{BatShape}" transform="translate(124 42) rotate(12) scale(.32)"/><path d="{BatShape}" transform="translate(30 4) rotate(8) scale(.24)"/></g></svg>
		""" );

	private static readonly HtmlString Web = Html( BuildWeb() );

	private static string BuildWeb()
	{
		double[] angles = [ .. new[] { 0, 15, 30, 45, 60, 75, 90 }.Select( d => d * Math.PI / 180 ) ];
		string P( double angle, double radius ) => $"{N( Math.Cos( angle ) * radius )} {N( Math.Sin( angle ) * radius )}";
		var d = new StringBuilder();

		foreach ( var angle in angles )
		{
			d.Append( $"M0 0L{P( angle, 118 )}" );
		}

		foreach ( var radius in new[] { 22, 40, 60, 82, 104 } )
		{
			d.Append( $"M{P( angles[ 0 ], radius )}" );

			for ( var i = 0; i < angles.Length - 1; i++ )
			{
				d.Append( $"Q{P( ( angles[ i ] + angles[ i + 1 ] ) / 2, radius * .86 )} {P( angles[ i + 1 ], radius )}" );
			}
		}

		d.Append( "M17 24V104" );
		const string legs = "M14 110q-6-5-10-1M14 113q-7-2-10 3M14 116q-6 1-8 7M15 118q-4 3-4 8M20 110q6-5 10-1M20 113q7-2 10 3M20 116q6 1 8 7M19 118q4 3 4 8";

		return $"""
			<svg class="th-web" viewBox="0 0 120 130" aria-hidden="true" focusable="false"><g fill="none" stroke-linecap="round">
			<path d="{d}" stroke="#fff" stroke-opacity=".7" stroke-width="3"/><path d="{d}" stroke="#1a1714" stroke-width="1.1"/>
			<path d="{legs}" stroke="#1a1714" stroke-width="1.6"/></g>
			<ellipse cx="17" cy="115" rx="5.2" ry="6.4" fill="#1a1714"/><circle cx="17" cy="106.6" r="3.2" fill="#1a1714"/></svg>
			""";
	}

	private const string PumpkinSvg = """
		<svg class="th-pumpkin" viewBox="0 0 140 120" aria-hidden="true" focusable="false">
		<g stroke="#1a1714" stroke-width="3.5" stroke-linejoin="round">
		<path d="M66 30C64 18 69 8 80 3C86 1 90 6 85 10C78 14 76 20 78 30Z" fill="#3a4a1c"/>
		<ellipse cx="38" cy="74" rx="34" ry="40" fill="#e8600c"/><ellipse cx="102" cy="74" rx="34" ry="40" fill="#e8600c"/>
		<ellipse cx="56" cy="72" rx="28" ry="44" fill="#ff7a1a"/><ellipse cx="84" cy="72" rx="28" ry="44" fill="#ff7a1a"/>
		<ellipse cx="70" cy="72" rx="22" ry="45" fill="#ff8a2e"/>
		</g>
		<g fill="#1a1714">
		<path d="M30 54L62 68L38 78Z"/><path d="M110 54L78 68L102 78Z"/><path d="M70 74L62 88H78Z"/>
		<path d="M24 88L36 95L42 89L50 98L58 91L64 100L70 93L76 100L82 91L90 98L98 89L104 95L116 88C108 110 32 110 24 88Z"/>
		</g>
		<g fill="#ffc53d"><path d="M50 72L56 70L52 75Z"/><path d="M90 72L84 70L88 75Z"/></g>
		<path d="M44 103L49 96L54 104ZM86 104L91 96L96 103Z" fill="#ff8a2e"/>
		</svg>
		""";

	private static readonly string[] Felt = [ "#ff8cc6", "#8fd3f4", "#b58cf0" ];

	private static string Flower( double x, double y, double r, string color )
	{
		var petals = new StringBuilder();

		for ( var i = 0; i < 5; i++ )
		{
			var angle = i / 5.0 * Math.PI * 2 - Math.PI / 2;
			petals.Append( $"""<circle cx="{N( x + Math.Cos( angle ) * r )}" cy="{N( y + Math.Sin( angle ) * r )}" r="{N( r * .95 )}"/>""" );
		}

		return $"""<g fill="{color}">{petals}</g><circle cx="{N( x )}" cy="{N( y )}" r="{N( r * .55 )}" fill="#fff3b0"/>""";
	}

	private static readonly HtmlString Garland = Html( BuildGarland() );

	private static string BuildGarland()
	{
		const int unit = 160, units = 20;
		( double X, double Length )[] vines = [ ( 20, 46 ), ( 60, 60 ), ( 100, 38 ), ( 140, 54 ) ];
		StringBuilder vine = new(), wires = new(), bulbs = new(), flowers = new();
		var k = 0;

		for ( var u = 0; u < units; u++ )
		{
			double ox = u * unit;

			for ( var i = 0; i < vines.Length; i++ )
			{
				var ( x, length ) = vines[ i ];
				var cx = ox + x;
				vine.Append( $"""<path d="M{N( cx )} 6V{N( length )}" stroke="#6cbf22" stroke-width="1.2"/>""" );

				var j = 0;
				for ( var y = 11.0; y < length; y += 6.5, j++ )
				{
					var dx = j % 2 == 1 ? 3.6 : -3.6;
					vine.Append( $"""<ellipse cx="{N( cx + dx )}" cy="{N( y )}" rx="5" ry="2.7" transform="rotate({( j % 2 == 1 ? 32 : -32 )} {N( cx + dx )} {N( y )})"/>""" );
				}

				flowers.Append( Flower( cx, i % 2 == 1 ? 15 : 26, 4.4, Felt[ k++ % 3 ] ) );
			}

			wires.Append( $"M{N( ox )} 7Q{N( ox + unit / 2.0 )} 66 {N( ox + unit )} 7" );

			for ( var t = .1; t < .95; t += .1 )
			{
				var x = Math.Pow( 1 - t, 2 ) * ox + 2 * ( 1 - t ) * t * ( ox + unit / 2.0 ) + t * t * ( ox + unit );
				var y = Math.Pow( 1 - t, 2 ) * 7 + 2 * ( 1 - t ) * t * 66 + t * t * 7;
				bulbs.Append( $"""<g class="th-bulb" style="animation-delay:-{N( x * 7.3 % 2.8 )}s"><circle cx="{N( x )}" cy="{N( y + 2 )}" r="5.6" fill="#ffd77a" fill-opacity=".38"/><circle cx="{N( x )}" cy="{N( y + 2 )}" r="2.4" fill="#fff1c4"/></g>""" );
			}
		}

		var width = unit * units;

		return $"""<svg class="th-garland" viewBox="0 0 {width} 64" preserveAspectRatio="xMinYMin slice" aria-hidden="true" focusable="false"><g fill="#9be34a">{vine}</g><path d="{wires}" fill="none" stroke="#e9dcae" stroke-opacity=".8" stroke-width="1.1"/>{bulbs}<rect width="{width}" height="6" fill="#9be34a"/><rect y="5" width="{width}" height="1.4" fill="#6cbf22"/>{flowers}</svg>""";
	}

	private static string BalloonArt( double cx, double cy, double rx, double ry, string baseColor, string light, string dark, string id, double knotY = 6 ) =>
		$"""
		<defs><radialGradient id="{id}" cx=".32" cy=".28" r=".8"><stop offset="0" stop-color="{light}"/><stop offset=".3" stop-color="{baseColor}"/><stop offset="1" stop-color="{dark}"/></radialGradient></defs>
		<path d="M{N( cx )} {N( cy - ry )}C{N( cx + rx * 1.1 )} {N( cy - ry )} {N( cx + rx )} {N( cy + ry * .6 )} {N( cx )} {N( cy + ry )}C{N( cx - rx )} {N( cy + ry * .6 )} {N( cx - rx * 1.1 )} {N( cy - ry )} {N( cx )} {N( cy - ry )}Z" fill="url(#{id})"/>
		<path d="M{N( cx - 3.5 )} {N( cy + ry + knotY )}L{N( cx )} {N( cy + ry - 1 )}L{N( cx + 3.5 )} {N( cy + ry + knotY )}Z" fill="{dark}"/>
		<ellipse cx="{N( cx - rx * .42 )}" cy="{N( cy - ry * .42 )}" rx="{N( rx * .16 )}" ry="{N( ry * .26 )}" transform="rotate(25 {N( cx - rx * .42 )} {N( cy - ry * .42 )})" fill="#fff" fill-opacity=".55"/>
		""";

	private static string Balloons()
	{
		( double Cx, double Cy, double Rx, double Ry, string Base, string Light, string Dark )[] balloons =
		[
			( 34, 40, 24, 28, "#c8b2f0", "#e6dbfb", "#9f86d6" ), ( 86, 36, 23, 27, "#a6e3c4", "#d6f5e5", "#73c49d" ),
			( 98, 86, 18, 22, "#ff9fcb", "#ffd0e6", "#e472a6" ), ( 58, 80, 24, 28, "#ffc29e", "#ffe2d0", "#ec9b6c" )
		];
		var strings = string.Concat( balloons.Select( b => $"M{N( b.Cx )} {N( b.Cy + b.Ry + 6 )}C{N( b.Cx - 4 )} {N( b.Cy + b.Ry + 26 )} 66 132 60 160" ) );
		var art = string.Concat( balloons.Select( b => BalloonArt( b.Cx, b.Cy, b.Rx, b.Ry, b.Base, b.Light, b.Dark, NextId( "bal" ) ) ) );

		return $"""<svg class="th-balloons" viewBox="0 0 124 170" aria-hidden="true" focusable="false"><path d="{strings}" fill="none" stroke="#f6eefa" stroke-width="1.1"/>{art}<path d="M60 160L50 154L51 166ZM60 160L70 154L69 166Z" fill="#d1267a"/><circle cx="60" cy="160" r="2.4" fill="#a81a60"/></svg>""";
	}

	private static readonly HtmlString MiniGarland = Html( BuildMiniGarland() );

	private static string BuildMiniGarland()
	{
		string[] colors = [ "#ff6fb0", "#5cc4ef", "#a678e8" ];
		var s = new StringBuilder();

		for ( int x = 6, i = 0; x < 1200; x += 14, i++ )
		{
			s.Append( Flower( x, 7, 2.4, colors[ i % 3 ] ) );
		}

		return $"""<svg viewBox="0 0 1200 13" preserveAspectRatio="xMinYMin slice" aria-hidden="true" focusable="false"><rect y="5.5" width="1200" height="2.6" fill="#5fb81e"/>{s}</svg>""";
	}

	private const string Scoop = "M8 60C2 30 22 4 50 4C78 4 98 30 92 60C91 66 86 66 85 72C84 82 76 82 76 72C76 67 71 66 67 70C64 76 66 92 59 92C52 92 55 76 51 71C47 67 41 68 38 73C35 80 37 104 29 104C21 104 25 80 22 73C19 68 13 68 11 74C9 80 4 80 4 72C4 67 9 66 8 60Z";

	private static string ScoopArt() => $"""
		<path d="{Scoop}" fill="#9e1f53" transform="translate(0 3)"/><path d="{Scoop}" fill="#c42d6b"/>
		<path d="M22 22C28 14 36 10 44 10" fill="none" stroke="#fff" stroke-opacity=".45" stroke-width="4" stroke-linecap="round"/>
		<g stroke-width="3.4" stroke-linecap="round"><path d="M14 40l3-6" stroke="#13a0ad"/><path d="M84 32l3 6" stroke="#f7d154"/><path d="M60 13l7-1" stroke="#fff"/><path d="M88 52l2-6" stroke="#13a0ad"/><path d="M11 54l5 3" stroke="#f7d154"/><path d="M27 28l3 5" stroke="#fff"/></g>
		<g transform="translate(76 6) rotate(20)"><circle r="9.5" fill="#d8f13a" stroke="#b6cc22"/><path d="M-6 -6.5C-2 -3 -2 3 -6 6.5M6 -6.5C2 -3 2 3 6 6.5" fill="none" stroke="#fff" stroke-width="1.6"/></g>
		""";

	private static string Cone()
	{
		var id = NextId( "cone" );
		var lines = new StringBuilder();

		for ( var i = 0; i <= 10; i++ )
		{
			lines.Append( $"M{-30 + i * 10} 60l60 70M{110 - i * 10} 60l-60 70" );
		}

		return $"""
			<svg class="th-cone" viewBox="0 0 80 130" aria-hidden="true" focusable="false"><defs><clipPath id="{id}"><path d="M10 62H70L40 126Z"/></clipPath></defs>
			<path d="M10 62H70L40 126Z" fill="#f0b85a" stroke="#b97425" stroke-width="2" stroke-linejoin="round"/>
			<path clip-path="url(#{id})" d="{lines}" stroke="#c98a36" stroke-width="1.8"/>
			<g transform="translate(6 8) scale(.68)">{ScoopArt()}</g></svg>
			""";
	}
}
