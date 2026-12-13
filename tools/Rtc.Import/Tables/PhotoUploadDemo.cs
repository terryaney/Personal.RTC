using Microsoft.EntityFrameworkCore;

namespace Rtc.Import.Tables;

/// <summary>With <c>Import:SampleData</c> on, an event running today and tomorrow, so Add a Club Photo has it picked in Goes To.</summary>
internal static class PhotoUploadDemo
{
	internal const string Title = "Round Robin (Demo)";
	private const string Slug = "round-robin-demo";

	internal static async Task<DateOnly> SeedAsync( RtcDbContext db, CancellationToken token )
	{
		var today = DateOnly.FromDateTime( ClubTime.Now( TimeProvider.System ) );
		if ( await db.Events.AnyAsync( e => e.Slug == Slug, token ) ) return today;

		var site = await db.Sites.SingleAsync( s => s.Code == "indoor", token );
		var row = new Event { Title = Title, Slug = Slug, IsRecurring = false, Who = "Adults", Site = site };
		row.Occurrences.Add( new EventOccurrence
		{
			Event = row, FirstDate = today, LastDate = today.AddDays( 1 ), StartTime = new( 18, 0 ), EndTime = new( 20, 0 ),
			Body = "Two evenings of mixed doubles with social time after. Walk the courts, snap a few pictures and add them here."
		} );
		db.Events.Add( row );
		await db.SaveChangesAsync( token );
		return today;
	}
}
