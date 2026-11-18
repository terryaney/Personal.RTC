using Rtc.Import.Report;
using Rtc.Web.Data;

namespace Rtc.Import.Tables;

/// <summary>A site's built-in rates; Prime-Time and PCT exist only at Indoor.</summary>
public sealed record SiteRates( CourtRate Standard, CourtRate? Prime, CourtRate? Pct, CourtRate NoCharge, CourtRate Custom );

/// <summary>The seeded rates, and the report table that later steps add their rate rows to.</summary>
public sealed record SeededRates( SiteRates Indoor, SiteRates Outdoor, TableReport Report );

/// <summary>The built-in rates: all five at Indoor, Court Time, No Charge and Custom at Outdoor; <see cref="SiteImport"/> prices them and adds the promotions.</summary>
public static class CourtRateSeed
{
	public static SeededRates Seed( SeededSites sites, RtcDbContext db, ImportReport report )
	{
		var table = report.Table( "CourtRate", sourceRows: null, "Site", "Kind", "Name", "Key", "Sort" );
		return new SeededRates(
			SeedSite( "Indoor", sites.Indoor, withPrimeAndPct: true, db, table ),
			SeedSite( "Outdoor", sites.Outdoor, withPrimeAndPct: false, db, table ),
			table );
	}

	private static SiteRates SeedSite( string siteName, Site site, bool withPrimeAndPct, RtcDbContext db, TableReport table )
	{
		var sort = 0;
		CourtRate Add( CourtRateKind kind, string name, string key, int? hourlyCents = null )
		{
			var rate = new CourtRate { Site = site, Kind = kind, Name = name, Key = key, HourlyCents = hourlyCents, Sort = ++sort };
			db.CourtRates.Add( rate );
			table.Row( siteName, kind, name, key, rate.Sort );
			return rate;
		}

		var standard = Add( CourtRateKind.Standard, "Court Time", "court-time" );
		var prime = withPrimeAndPct ? Add( CourtRateKind.Prime, "Prime-Time", "prime-time" ) : null;
		var pct = withPrimeAndPct ? Add( CourtRateKind.Pct, "Permanent Court Time", "pct" ) : null;
		return new SiteRates( standard, prime, pct, Add( CourtRateKind.NoCharge, "No Charge", "no-charge", hourlyCents: 0 ), Add( CourtRateKind.Custom, "Custom Rate", "custom" ) );
	}
}
