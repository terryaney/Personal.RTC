using Microsoft.EntityFrameworkCore;
using Rtc.Import.Report;

namespace Rtc.Import.Tables;

internal static class ProgramScheduleImport
{
	private static readonly DateOnly[] IbmDates =
	[
		new( 2026, 11, 15 ), new( 2026, 11, 29 ), new( 2026, 12, 13 ),
		new( 2027, 1, 3 ), new( 2027, 1, 17 ), new( 2027, 1, 31 ),
		new( 2027, 2, 21 ), new( 2027, 3, 7 ), new( 2027, 3, 21 ),
		new( 2027, 4, 4 ), new( 2027, 4, 18 )
	];

	public static async Task ImportAsync( Site indoor, RtcDbContext db, ImportReport report, CancellationToken cancellationToken )
	{
		var courts = await db.Courts.Where( c => c.SiteId == indoor.Id && c.Active && c.Number >= 1 && c.Number <= 6 )
			.OrderBy( c => c.Number ).ToListAsync( cancellationToken );
		if ( courts.Count != 6 ) throw new InvalidOperationException( "IBM requires Indoor courts 1-6." );

		var group = new PctGroup { Site = indoor, Name = "IBM" };
		var start = new TimeOnly( 19, 30 );
		var end = new TimeOnly( 21, 0 );
		var now = ClubTime.Now( TimeProvider.System );
		var table = report.Table( "Confirmed court schedule", IbmDates.Length, "Site", "Group", "Date", "Start", "End", "Courts" );
		db.PctGroups.Add( group );

		foreach ( var date in IbmDates )
		{
			var booking = new Booking
			{
				Site = indoor, PctGroup = group, Type = BookingType.Pct, Date = date,
				Start = start, End = end, CreatedBy = "import", CreatedAt = now
			};

			foreach ( var court in courts )
			{
				var segment = new BookingSegment { Court = court, Booking = booking, Start = start, End = end };
				segment.FillSlots( date );
				booking.Segments.Add( segment );
			}

			db.Bookings.Add( booking );
			table.Row( indoor.Name, group.Name, date.ToString( "yyyy-MM-dd" ), SiteHours.Clock( start ), SiteHours.Clock( end ), "1-6" );
		}

		await db.SaveChangesAsync( cancellationToken );
	}
}
