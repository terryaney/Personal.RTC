using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Admin.Maintenance;

/// <summary>The live texts and code that use a value a site's draft removes or renames, so they'd show nothing after Apply.</summary>
public static class BrokenTokens
{
	/// <param name="NewName">The name the value has in the draft when its row's key was renamed; null when the draft removed it.</param>
	public sealed record Token( string Name, string? NewName );

	/// <param name="Title">The use's card title, e.g. "What's New · Spring Clinic".</param>
	public sealed record Location( string Title, bool IsCode, IReadOnlyList<Token> Tokens );

	/// <returns>Each location using a value of <paramref name="siteCode"/> that live has and the draft doesn't: staff texts first, then code.</returns>
	public static async Task<IReadOnlyList<Location>> FindAsync( RtcDbContext live, RtcDbContext draft, string siteCode )
	{
		var sitePrefix = $"{siteCode}.";
		var draftNames = ( await DataValues.LoadAsync( draft ) ).Select( v => v.Name ).ToHashSet( StringComparer.OrdinalIgnoreCase );
		var lost = ( await DataValues.LoadAsync( live ) )
			.Select( v => v.Name )
			.Where( n => n.StartsWith( sitePrefix, StringComparison.OrdinalIgnoreCase ) && !draftNames.Contains( n ) )
			.ToHashSet( StringComparer.OrdinalIgnoreCase );

		if ( lost.Count == 0 ) return [];

		var renames = Renames( await KeyPrefixesAsync( live, siteCode ), await KeyPrefixesAsync( draft, siteCode ) );

		string? NewName( string name )
		{
			var rename = renames
				.Where( r => name.StartsWith( r.Old, StringComparison.OrdinalIgnoreCase ) )
				.MaxBy( r => r.Old.Length );
			var renamed = rename is null ? null : $"{rename.New}{name[ rename.Old.Length.. ]}";

			return renamed is not null && draftNames.Contains( renamed ) ? renamed : null;
		}

		return
		[
			.. ( await DataValues.LoadUsesAsync( live ) )
				.Where( u => lost.Contains( u.Name ) )
				.GroupBy( u => u.Location.Id )
				.Select( g => new Location(
					g.First().Location.Title,
					g.First().Location.Code is not null,
					[ .. g.Select( u => u.Name ).Distinct( StringComparer.OrdinalIgnoreCase ).Order( StringComparer.Ordinal ).Select( n => new Token( n, NewName( n ) ) ) ]
				) )
				.OrderBy( l => l.IsCode )
				.ThenBy( l => l.Title, StringComparer.Ordinal )
		];
	}

	/// <returns>The download's Markdown: one heading per location and a checkbox per token to correct.</returns>
	public static string Checklist( string siteName, DateOnly today, IReadOnlyList<Location> locations )
	{
		var text = new StringBuilder();
		text.Append( CultureInfo.InvariantCulture, $"# {siteName} Draft: Values to Correct\n\n" );
		text.Append( CultureInfo.InvariantCulture, $"Checked {today.ToString( "MMMM d, yyyy", CultureInfo.InvariantCulture )}. After Apply, each of these shows nothing in the value's place until it's corrected.\n" );

		if ( locations.Count == 0 )
		{
			text.Append( "\nNothing to correct: no live text or code uses a value this draft removes or renames.\n" );
		}

		foreach ( var location in locations )
		{
			text.Append( CultureInfo.InvariantCulture, $"\n## {location.Title}\n\n" );

			foreach ( var token in location.Tokens )
			{
				text.Append( CultureInfo.InvariantCulture, $"- [ ] {Fix( token )}\n" );
			}

			if ( location.IsCode )
			{
				text.Append( "\nAsk Terry to change the code.\n" );
			}
		}

		return text.ToString();
	}

	/// <returns>"`&#91;indoor.dues.family.price](value)`: renamed; use `[…](value)`", or "…: removed; replace it or take it out".</returns>
	private static string Fix( Token token ) =>
		token.NewName is { } renamed
			? $"`[{token.Name}](value)`: renamed; use `[{renamed}](value)`"
			: $"`[{token.Name}](value)`: removed; replace it or take it out";

	/// <returns>Each keyed row's token prefix by table and id, e.g. "due:4" → "indoor.dues.family.".</returns>
	private static async Task<Dictionary<string, string>> KeyPrefixesAsync( RtcDbContext db, string siteCode )
	{
		var prefixes = new Dictionary<string, string>();
		var site = await db.Sites.AsNoTracking().Where( s => s.Code == siteCode ).Select( s => s.Id ).SingleAsync();

		foreach ( var season in await db.SiteSeasons.AsNoTracking().Where( s => s.SiteId == site && s.Key != null ).Select( s => new { s.Id, s.Key } ).ToListAsync() )
		{
			prefixes[ $"season:{season.Id}" ] = DataValues.SeasonPrefix( siteCode, season.Key )!;
		}

		foreach ( var program in await db.SitePrograms.AsNoTracking().Where( p => p.SiteId == site && !p.IsDeleted && p.Key != null ).Select( p => new { p.Id, p.Key, p.Levels } ).ToListAsync() )
		{
			var prefix = DataValues.ProgramPrefix( siteCode, program.Key )!;
			prefixes[ $"program:{program.Id}" ] = prefix;
			foreach ( var level in program.Levels.Where( l => l.DataValueKey is not null ) )
			{
				prefixes[ $"level:{program.Id}:{level.Key}" ] = DataValues.LevelPrefix( prefix, level.DataValueKey )!;
			}
		}

		foreach ( var due in await db.MembershipDues.AsNoTracking().Where( d => d.SiteId == site && d.Key != null ).Select( d => new { d.Id, d.Key } ).ToListAsync() )
		{
			prefixes[ $"due:{due.Id}" ] = $"{siteCode}.dues.{due.Key}.";
		}

		foreach ( var rate in await db.CourtRates.AsNoTracking().Where( r => r.SiteId == site && !r.IsDeleted && r.Key != null ).Select( r => new { r.Id, r.Key } ).ToListAsync() )
		{
			prefixes[ $"rate:{rate.Id}" ] = $"{siteCode}.rates.{rate.Key}.";
		}

		var groups = await db.PriceGroups.AsNoTracking().Where( g => g.SiteId == site && g.Key != null ).Select( g => new { g.Id, g.Key } ).ToListAsync();

		foreach ( var group in groups )
		{
			prefixes[ $"group:{group.Id}" ] = $"{siteCode}.{group.Key}.";
		}

		var groupKeys = groups.ToDictionary( g => g.Id, g => g.Key );
		var groupIds = groupKeys.Keys.ToList();

		foreach ( var item in await db.PriceItems.AsNoTracking().Where( i => groupIds.Contains( i.PriceGroupId ) && i.Key != null ).Select( i => new { i.Id, i.PriceGroupId, i.Key } ).ToListAsync() )
		{
			prefixes[ $"item:{item.Id}" ] = $"{siteCode}.{groupKeys[ item.PriceGroupId ]}.{item.Key}.";
		}

		return prefixes;
	}

	private sealed record Rename( string Old, string New );

	private static List<Rename> Renames( Dictionary<string, string> live, Dictionary<string, string> draft ) =>
	[
		.. live
			.Where( p => draft.TryGetValue( p.Key, out var renamed ) && !string.Equals( renamed, p.Value, StringComparison.OrdinalIgnoreCase ) )
			.Select( p => new Rename( p.Value, draft[ p.Key ] ) )
	];
}
