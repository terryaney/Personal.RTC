using Rtc.Import.Report;
using Rtc.Import.Source;

namespace Rtc.Import.Tables;

public static class MembershipDueImport
{
	public static void Import( RtcSettings source, SeededSites sites, RtcDbContext db, ImportReport report )
	{
		var blocks = new[]
		{
			( Name: "Indoor", Site: sites.Indoor, Period: MembershipPeriod.Month, Dues: source.Indoor.MembershipDues ),
			( Name: "Outdoor", Site: sites.Outdoor, Period: MembershipPeriod.Season, Dues: source.Outdoor.MembershipDues )
		};

		var table = report.Table(
			"MembershipDue",
			sourceRows: blocks.Sum( b => b.Dues.Length ),
			"Site", "Sort", "Label", "Source value", "PriceCents", "Period" );

		foreach ( var block in blocks )
		{
			var sort = 0;
			foreach ( var due in block.Dues )
			{
				var where = $"{block.Name} MembershipDues \"{due.Key}\"";
				var cents = Parse.Cents( due.Value );

				if ( cents is null )
				{
					table.NotParsed( where, due.Value, "Not a plain dollar amount; row skipped" );
					continue;
				}

				if ( string.Equals( due.Key, "Guest Fee", StringComparison.OrdinalIgnoreCase ) )
				{
					block.Site.GuestFeeCents = cents;
					table.Moved( where, due.Value, $"Site.GuestFeeCents = {cents} on {block.Name}" );
					continue;
				}

				sort++;
				db.MembershipDues.Add( new MembershipDue
				{
					Site = block.Site,
					Label = due.Key,
					PriceCents = cents.Value,
					Period = block.Period,
					CoversHousehold = due.Key is "Family" || block.Name == "Indoor" && due.Key is "Couple" or "Senior Couple",
					Sort = sort
				} );
				table.Row( block.Name, sort, due.Key, due.Value, cents, block.Period );
			}
		}
	}
}
