using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Admin.Maintenance;

/// <summary>The Start Seasonal Maintenance dialog: the site's ended seasons, each ticked one copied into the new draft with new dates.</summary>
/// <param name="Taken">Every season's dates, which the new ones can't overlap.</param>
public sealed record NewSeasons( string SiteCode, string SiteName, string EnterUrl, IReadOnlyList<NewSeasons.Ended> Seasons, IReadOnlyList<NewSeasons.Span> Taken )
{
	/// <param name="NewFirst">Suggested: the same dates a year on, or as many years as it takes to end today or later.</param>
	public sealed record Ended( int Id, string Name, DateOnly FirstDate, DateOnly LastDate, DateOnly NewFirst, DateOnly NewLast );

	public sealed record Span( DateOnly First, DateOnly Last );

	public sealed class Input
	{
		public DateOnly? FirstDate { get; set; }
		public DateOnly? LastDate { get; set; }
	}

	public string ModalId => $"start-maintenance-{SiteCode}";

	public static async Task<NewSeasons> LoadAsync( RtcDbContext db, Site site, string enterUrl, DateOnly today )
	{
		var seasons = await db.SiteSeasons.AsNoTracking().Where( s => s.SiteId == site.Id ).OrderBy( s => s.FirstDate ).ToListAsync();

		return new( site.Code, site.Name, enterUrl, [ .. EndedSeasons( seasons, today ) ], [ .. seasons.Select( s => new Span( s.FirstDate, s.LastDate ) ) ] );
	}

	/// <returns>Seasons over before <paramref name="today"/> with no later season of the same key, or of the same name when unkeyed.</returns>
	public static IEnumerable<Ended> EndedSeasons( IReadOnlyList<SiteSeason> seasons, DateOnly today ) =>
		seasons
			.Where( s => s.LastDate < today && !seasons.Any( o => o.FirstDate > s.LastDate && SameSeason( s, o ) ) )
			.Select( s =>
			{
				var years = 1;
				while ( s.LastDate.AddYears( years ) < today ) years++;
				return new Ended( s.Id, s.Name, s.FirstDate, s.LastDate, s.FirstDate.AddYears( years ), s.LastDate.AddYears( years ) );
			} );

	/// <returns>The problem with the new seasons' dates, or null when each ends on or after it starts and none overlaps another season.</returns>
	public static string? Problem( IReadOnlyList<SiteSeason> seasons, IReadOnlyDictionary<int, Input> picked )
	{
		var spans = seasons.Select( s => new Span( s.FirstDate, s.LastDate ) ).ToList();

		foreach ( var (id, input) in picked )
		{
			if ( seasons.FirstOrDefault( s => s.Id == id ) is not { } season ) return "A season to copy is no longer there.";

			if ( input.FirstDate is not { } first || input.LastDate is not { } last || last < first )
			{
				return $"Enter {season.Name}'s new First Day and a Last Day on or after it.";
			}

			if ( spans.Any( s => s.First <= last && s.Last >= first ) )
			{
				return $"{season.Name}'s new dates overlap another season. Pick dates outside every other season.";
			}

			spans.Add( new( first, last ) );
		}

		return null;
	}

	private static bool SameSeason( SiteSeason season, SiteSeason other ) => season.Key is not null
		? other.Key == season.Key
		: string.Equals( other.Name.Trim(), season.Name.Trim(), StringComparison.OrdinalIgnoreCase );
}
