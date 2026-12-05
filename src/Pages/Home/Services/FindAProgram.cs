using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.Home;

/// <summary>Find a Program: the current season site's programs with their members' prices, then its Private Lessons and Birthday Parties (RTC-07).</summary>
public static class FindAProgram
{
	public sealed record Column( string Title, IReadOnlyList<PriceLine> Lines );

	public sealed record View( string SiteName, IReadOnlyList<Column> Columns );

	public static async Task<View> LoadAsync( RtcDbContext db, Site site, IReadOnlyList<SiteProgram> programs )
	{
		var services = await db.PriceGroups.AsNoTracking()
			.Where( g => g.SiteId == site.Id && !g.IsDeleted && ( g.Code == PriceGroup.PrivatesCode || g.Code == PriceGroup.BirthdaysCode ) )
			.Select( g => new
			{
				g.Code,
				g.Name,
				From = db.PriceItems.Where( i => i.PriceGroupId == g.Id && !i.IsDeleted && i.PriceCents != null ).Min( i => i.PriceCents )
			} )
			.ToListAsync();

		var ofSite = programs.Where( p => p.SiteId == site.Id ).ToList();

		PriceLine Program( SiteProgram p ) => new(
			p.MediumName ?? p.Name,
			$"~/{site.Code}/programs/{p.Slug}",
			p.PriceCents is { } cents ? Money( cents ) : null,
			p.PriceCents is not null && !string.IsNullOrWhiteSpace( p.PriceUnit ) ? $"/{p.PriceUnit.Trim().ToLowerInvariant()}" : null
		);

		IEnumerable<PriceLine> Service( string code, string path ) => services
			.Where( s => s.Code == code )
			.Select( s => new PriceLine( s.Name, path, s.From is { } cents ? Money( cents ) : null, s.From is null ? null : "and up" ) );

		var columns = new List<Column>
		{
			new( "Juniors", [ .. ofSite.Where( p => p.Group == ProgramGroup.Junior ).Select( Program ) ] ),
			new( "Adults", [ .. ofSite.Where( p => p.Group == ProgramGroup.Adult ).Select( Program ) ] ),
			new( "Seniors & More", [
				.. ofSite.Where( p => p.Group == ProgramGroup.Senior ).Select( Program ),
				.. Service( PriceGroup.PrivatesCode, "~/lessons" ),
				.. Service( PriceGroup.BirthdaysCode, "~/parties" )
			] )
		};

		return new View( site.Name, [ .. columns.Where( c => c.Lines.Count > 0 ) ] );
	}

	private static string Money( int cents ) => cents == 0 ? "Free" : cents % 100 == 0 ? $"${cents / 100}" : $"${cents / 100m:0.00}";
}
