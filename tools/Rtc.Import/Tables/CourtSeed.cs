using Rtc.Import.Report;
using Rtc.Web.Data;

namespace Rtc.Import.Tables;

public static class CourtSeed
{
	public static void Seed( SeededSites sites, RtcDbContext db, ImportReport report )
	{
		var blocks = new[]
		{
			( Name: "Indoor", Site: sites.Indoor, Count: 6 ),
			( Name: "Outdoor", Site: sites.Outdoor, Count: 14 )
		};

		var table = report.Table( "Court", sourceRows: null, "Site", "Number", "Name", "Active" );
		foreach ( var block in blocks )
		{
			for ( var number = 1; number <= block.Count; number++ )
			{
				var court = new Court { Site = block.Site, Number = number, Name = $"Court {number}", Active = true };
				db.Courts.Add( court );
				table.Row( block.Name, court.Number, court.Name, court.Active );
			}
		}
	}
}
