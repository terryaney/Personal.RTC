using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Infrastructure;

public sealed class LessonPrices
{
	private readonly Dictionary<string, int> prices = new( StringComparer.OrdinalIgnoreCase );

	public static string? Key( string label ) => label.ToLowerInvariant() switch
	{
		"members, 1 hour" => "member-hour",
		"members, 30 minutes" => "member-half-hour",
		"public, 1 hour" => "public-hour",
		"public, 30 minutes" => "public-half-hour",
		_ => null
	};

	public static async Task<LessonPrices> LoadAsync( RtcDbContext db )
	{
		var items = await db.PriceItems.AsNoTracking()
			.Where( p => p.PriceGroup.Code == PriceGroup.PrivatesCode && p.PriceGroup.Site.Code == "indoor"
				&& !p.PriceGroup.IsDeleted && !p.IsDeleted && p.PriceCents != null )
			.Select( p => new { p.Key, p.Label, p.PriceCents } ).ToListAsync();
		var result = new LessonPrices();
		foreach ( var item in items )
		{
			if ( ( item.Key ?? Key( item.Label ) ) is { } key ) result.prices[key] = item.PriceCents!.Value;
		}
		return result;
	}

	public int? Amount( bool member, int minutes )
	{
		var kind = member ? "member" : "public";
		if ( minutes >= 60 && !prices.ContainsKey( kind + "-hour" ) || minutes % 60 != 0 && !prices.ContainsKey( kind + "-half-hour" ) ) return null;
		return minutes / 60 * prices.GetValueOrDefault( kind + "-hour" ) + minutes % 60 / 30 * prices.GetValueOrDefault( kind + "-half-hour" );
	}
}
