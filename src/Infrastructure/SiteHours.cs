using System.Globalization;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Infrastructure;

/// <summary>When a site is open on a day: an exception for the date wins, else the season covering it, else closed (RTC-04).</summary>
public sealed class SiteHours
{
	public sealed record Range( TimeOnly Opens, TimeOnly Closes );

	/// <param name="Ranges">Open times in order; empty when the site is closed all day.</param>
	/// <param name="InSeason">False when no season covers the day, so it's closed for the season.</param>
	/// <param name="Usual">The season's hours for the day before any exception; null or empty out of season.</param>
	/// <param name="Reason">The reasons of the day's Closed and Special Hours exceptions, joined; null with none.</param>
	public sealed record Day( DateOnly Date, IReadOnlyList<Range> Ranges, bool InSeason, IReadOnlyList<Range>? Usual = null, string? Reason = null )
	{
		internal IReadOnlyList<SiteException> Exceptions { get; init; } = [];
		internal IReadOnlyList<Range> BeforeClosures { get; init; } = [];
		public bool IsOpen => Ranges.Count > 0;
		public bool Covers( TimeOnly start, TimeOnly end ) => Ranges.Any( r => r.Opens <= start && end <= r.Closes );

		/// <summary>The times a court grid covers: the open hours and the usual hours an exception closed.</summary>
		public IReadOnlyList<Range> Span => [ .. Ranges.Concat( Usual ?? [] ) ];
	}

	private readonly List<SiteSeason> seasons;
	private readonly ILookup<int, SeasonHours> hours;
	private readonly List<SiteException> exceptions;

	private SiteHours( List<SiteSeason> seasons, List<SeasonHours> hours, List<SiteException> exceptions )
	{
		this.seasons = seasons;
		this.hours = hours.ToLookup( h => h.SeasonId );
		this.exceptions = exceptions;
	}

	/// <summary>Loads every site's seasons and the exceptions touching <paramref name="first"/> to <paramref name="last"/>.</summary>
	public static async Task<SiteHours> LoadAsync( RtcDbContext db, DateOnly first, DateOnly last ) => new(
		await db.SiteSeasons.AsNoTracking().ToListAsync(),
		await db.SeasonHours.AsNoTracking().ToListAsync(),
		await db.SiteExceptions.AsNoTracking().Where( e => !e.IsDeleted && e.FirstDate <= last && e.LastDate >= first ).OrderBy( e => e.Id ).ToListAsync()
	);

	public Day For( int siteId, DateOnly date )
	{
		var season = seasons.FirstOrDefault( s => s.SiteId == siteId && s.FirstDate <= date && s.LastDate >= date );
		var ranges = season is null
			? new List<Range>()
			: [ .. hours[ season.Id ].Where( h => h.Weekday == date.DayOfWeek ).Select( h => new Range( h.Opens, h.Closes ) ) ];

		// Special hours replace the day first, so a partial closure on the same day still cuts into them.
		var today = exceptions
			.Where( e => e.SiteId == siteId && e.FirstDate <= date && e.LastDate >= date )
			.OrderBy( e => e.Kind switch { SiteExceptionKind.Special => 0, SiteExceptionKind.Extra => 1, _ => 2 } )
			.ToList();
		var usual = ranges;
		List<Range>? beforeClosures = null;

		foreach ( var exception in today )
		{
			if ( exception.Kind == SiteExceptionKind.Closed ) beforeClosures ??= ranges;
			ranges = Apply( ranges, exception );
		}

		var reasons = today
			.Where( e => e.Kind != SiteExceptionKind.Extra && !string.IsNullOrWhiteSpace( e.Reason ) )
			.Select( e => e.Reason!.Trim() )
			.Distinct()
			.ToList();

		return new Day( date, [ .. ranges.OrderBy( r => r.Opens ) ], season is not null, usual, reasons.Count == 0 ? null : string.Join( "; ", reasons ) )
		{
			Exceptions = today,
			BeforeClosures = beforeClosures ?? ranges
		};
	}

	/// <returns>"8:00am-10:00pm", several ranges joined with ", ".</returns>
	public static string Format( IEnumerable<Range> ranges ) =>
		string.Join( ", ", ranges.Select( r => $"{Clock( r.Opens )}-{Clock( r.Closes )}" ) );

	/// <returns>"8:00am", "12:30pm".</returns>
	public static string Clock( TimeOnly time ) => time.ToString( "h:mmtt", CultureInfo.InvariantCulture ).ToLowerInvariant();

	private static List<Range> Apply( List<Range> ranges, SiteException exception )
	{
		var whole = exception.Opens is null || exception.Closes is null;

		switch ( exception.Kind )
		{
			case SiteExceptionKind.Closed when whole:
				return [];

			case SiteExceptionKind.Closed:
				return [ .. ranges.SelectMany( r => Subtract( r, new Range( exception.Opens!.Value, exception.Closes!.Value ) ) ) ];

			case SiteExceptionKind.Special:
				return whole ? ranges : [ new Range( exception.Opens!.Value, exception.Closes!.Value ) ];

			case SiteExceptionKind.Extra when !whole:
				return Merge( [ .. ranges, new Range( exception.Opens!.Value, exception.Closes!.Value ) ] );

			default:
				return ranges;
		}
	}

	private static IEnumerable<Range> Subtract( Range open, Range shut )
	{
		if ( shut.Closes <= open.Opens || shut.Opens >= open.Closes )
		{
			yield return open;
			yield break;
		}

		if ( shut.Opens > open.Opens ) yield return open with { Closes = shut.Opens };
		if ( shut.Closes < open.Closes ) yield return open with { Opens = shut.Closes };
	}

	private static List<Range> Merge( IEnumerable<Range> ranges )
	{
		var merged = new List<Range>();

		foreach ( var range in ranges.OrderBy( r => r.Opens ) )
		{
			if ( merged.Count > 0 && range.Opens <= merged[ ^1 ].Closes )
			{
				merged[ ^1 ] = merged[ ^1 ] with { Closes = range.Closes > merged[ ^1 ].Closes ? range.Closes : merged[ ^1 ].Closes };
			}
			else
			{
				merged.Add( range );
			}
		}

		return merged;
	}
}
