using Microsoft.EntityFrameworkCore;

namespace Rtc.Import.Tables;

/// <summary>With <c>Import:SampleData</c> on, a two-evening event starting the day after the club presentation, so Home shows it under Tomorrow (Terry, 2026-12-13).</summary>
internal static class PhotoUploadDemo
{
	internal const string Title = "Round Robin (Demo)";
	private const string Slug = "round-robin-demo";
	private static readonly DateOnly FirstDay = BookingClosureDemo.DemoDate.AddDays( 1 );

	internal static async Task<DateOnly> SeedAsync( RtcDbContext db, CancellationToken token )
	{
		if ( await db.Events.AnyAsync( e => e.Slug == Slug, token ) ) return FirstDay;

		var site = await db.Sites.SingleAsync( s => s.Code == "indoor", token );
		var row = new Event { Title = Title, Slug = Slug, Who = "Adults", Site = site };
		row.Occurrences.Add( new EventOccurrence
		{
			Event = row, FirstDate = FirstDay, LastDate = FirstDay.AddDays( 1 ), StartTime = new( 18, 0 ), EndTime = new( 20, 0 ),
			Body = "Two evenings of mixed doubles with social time after. Walk the courts, snap a few pictures and add them here."
		} );
		db.Events.Add( row );
		await db.SaveChangesAsync( token );
		return FirstDay;
	}
}
