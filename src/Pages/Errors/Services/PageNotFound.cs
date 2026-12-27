using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Home;
using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.Errors;

/// <summary>The 404: the missing path, up to three guesses from its words, and where to go instead (RTC-01, Error pages).</summary>
public static partial class PageNotFound
{
	private const int MaxGuesses = 3;

	/// <summary>Stands for the current season's site's Court Availability, known only per request.</summary>
	private const string CourtsGuess = "~/courts";

	/// <param name="Path">App-relative.</param>
	public sealed record Guess( string Name, string Path );

	/// <param name="RequestedPath">The path asked for, with the path base.</param>
	/// <param name="ProgramsLabel">"Indoor Programs", for the current season's site.</param>
	/// <param name="Sites">Indoor, then Outdoor.</param>
	/// <param name="CourtsPath">The current season's site's Court Availability, app-relative; null when it's turned off for this visitor.</param>
	public sealed record View( string RequestedPath, IReadOnlyList<Guess> Guesses, string ProgramsLabel, IReadOnlyList<PublicLayout.SiteInfo> Sites, string? CourtsPath );

	private static readonly HashSet<string> Ignored = [ .. new[] { "rtc", "aspx", "html", "htm", "php", "www", "default", "index", "page", "the", "and", "for", "tennis", "program", "site" }.Select( Stem ) ];

	private static readonly (string[] Words, ProgramGroup Group)[] GroupTopics =
	[
		( [ "junior", "jd", "kid", "youth", "child", "children" ], ProgramGroup.Junior ),
		( [ "adult" ], ProgramGroup.Adult ),
		( [ "senior" ], ProgramGroup.Senior )
	];

	private static readonly (string[] Words, Guess Page)[] PageTopics =
	[
		( [ "court", "reserve", "reservation", "book", "booking", "availability", "available" ], new( "Court Availability", CourtsGuess ) ),
		( [ "lesson", "private" ], new( "Private Lessons", "~/lessons" ) ),
		( [ "pro", "coach", "instructor" ], new( "Our Pros", "~/pros" ) ),
		( [ "shop", "string", "stringing", "racquet", "racket" ], new( "Pro Shop", "~/pro-shop" ) ),
		( [ "party", "parties", "birthday" ], new( "Parties & Birthdays", "~/parties" ) ),
		( [ "event", "tournament" ], new( "Events", "~/events" ) )
	];

	private static readonly string[] SiteTopics = [ "contact", "hours", "direction", "location", "about", "member", "membership", "dues", "fee", "rate", "price" ];

	public static async Task<View> LoadAsync( RtcDbContext db, TimeProvider time, string requestedPath, bool courts = true )
	{
		var sites = await db.Sites.AsNoTracking().OrderBy( s => s.Id ).ToListAsync();
		var currentCode = await CurrentSeason.TodayAsync( db, sites, ClubTime.Today( time ) );
		var current = sites.Single( s => s.Code == currentCode );
		var courtsPath = courts ? HomeHero.CourtsPath( currentCode ) : null;

		var programs = await db.SitePrograms.AsNoTracking()
			.Where( p => p.Active && !p.IsDeleted && !p.Hidden )
			.OrderBy( p => p.Sort )
			.Select( p => new { p.SiteId, p.Group, p.Name, p.MediumName, p.Slug } )
			.ToListAsync();

		var words = Words( requestedPath );
		var guesses = new List<Guess>();

		void Add( Guess guess )
		{
			if ( guesses.Count < MaxGuesses && guesses.All( g => g.Path != guess.Path && g.Name != guess.Name ) )
			{
				guesses.Add( guess );
			}
		}

		var ordered = programs
			.OrderBy( p => p.SiteId != current.Id )
			.Select( p => new { p.Group, p.Name, Words = Words( $"{p.Name} {p.MediumName} {p.Slug}" ), Guess = new Guess( p.Name, $"~/{sites.Single( s => s.Id == p.SiteId ).Code}/programs/{p.Slug}" ) } )
			.ToList();

		foreach ( var program in ordered.Select( p => new { p.Guess, Hits = p.Words.Count( words.Contains ) } ).Where( p => p.Hits > 0 ).OrderByDescending( p => p.Hits ) )
		{
			Add( program.Guess );
		}

		foreach ( var (_, group) in GroupTopics.Where( t => t.Words.Any( w => words.Contains( Stem( w ) ) ) ) )
		{
			foreach ( var program in ordered.Where( p => p.Group == group ) )
			{
				Add( program.Guess );
			}
		}

		foreach ( var (_, page) in PageTopics.Where( t => t.Words.Any( w => words.Contains( Stem( w ) ) ) ) )
		{
			if ( page.Path != CourtsGuess ) Add( page );
			else if ( courtsPath is not null ) Add( page with { Path = courtsPath } );
		}

		foreach ( var site in sites )
		{
			if ( words.Contains( Stem( site.Code ) ) || SiteTopics.Any( w => words.Contains( Stem( w ) ) ) )
			{
				Add( new Guess( site.Name, $"~/{site.Code}" ) );
			}
		}

		return new View( requestedPath, guesses, $"{PublicLayout.ShortName( current )} Programs", [ .. sites.Select( PublicLayout.Info ) ], courtsPath );
	}

	private static HashSet<string> Words( string text ) =>
	[
		.. WordSplit().Split( CamelCase().Replace( text, "$1 $2" ).ToLowerInvariant() )
			.Select( Stem )
			.Where( w => w.Length >= 2 && !Ignored.Contains( w ) )
	];

	private static string Stem( string word ) => word.Length > 3 && word.EndsWith( 's' ) ? word[ ..^1 ] : word;

	[GeneratedRegex( "([a-z])([A-Z])" )]
	private static partial Regex CamelCase();

	[GeneratedRegex( "[^a-z0-9]+" )]
	private static partial Regex WordSplit();
}
