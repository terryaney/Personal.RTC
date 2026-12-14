using Rtc.Import.Report;

namespace Rtc.Import.Tables;

public sealed record SeededSites( Site Indoor, Site Outdoor );

public static class SiteSeed
{
	public static SeededSites Seed( RtcDbContext db, ImportReport report )
	{
		var indoor = new Site { Code = "indoor", Name = "Indoor Site", BookingWindowDays = 7, MaxActivePublicBookings = 2 };
		var outdoor = new Site { Code = "outdoor", Name = "Outdoor Site", BookingWindowDays = 7, MaxActivePublicBookings = 2 };
		db.Sites.AddRange( indoor, outdoor );

		var table = report.Table( "Site", sourceRows: null, "Code", "Name", "BookingWindowDays", "MaxActivePublicBookings" );
		foreach ( var site in new[] { indoor, outdoor } )
		{
			table.Row( site.Code, site.Name, site.BookingWindowDays, site.MaxActivePublicBookings );
		}

		return new SeededSites( indoor, outdoor );
	}
}
