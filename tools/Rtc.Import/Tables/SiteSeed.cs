using Rtc.Import.Report;
using Rtc.Web.Data;

namespace Rtc.Import.Tables;

public sealed record SeededSites( Site Indoor, Site Outdoor );

public static class SiteSeed
{
	public static SeededSites Seed( RtcDbContext db, ImportReport report )
	{
		var indoor = new Site { Code = "indoor", Name = "Indoor Site", BookingWindowDays = 7 };
		var outdoor = new Site { Code = "outdoor", Name = "Outdoor Site", BookingWindowDays = 7 };
		db.Sites.AddRange( indoor, outdoor );

		var table = report.Table( "Site", sourceRows: null, "Code", "Name", "BookingWindowDays" );
		foreach ( var site in new[] { indoor, outdoor } )
		{
			table.Row( site.Code, site.Name, site.BookingWindowDays );
		}

		return new SeededSites( indoor, outdoor );
	}
}
