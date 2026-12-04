using Microsoft.EntityFrameworkCore;

namespace Rtc.Import.Tables;

internal static class BookingClosureDemo
{
	private const string Reason = "Indoor maintenance (Bookings CSV demo)";

	internal static async Task<DateOnly> SeedAsync( RtcDbContext db, CancellationToken token )
	{
		await using var transaction = await db.Database.BeginTransactionAsync( token );
		var site = await db.Sites.SingleAsync( s => s.Code == "indoor", token );
		var existing = await db.SiteExceptions.Where( e => e.SiteId == site.Id && e.Reason == Reason && !e.IsDeleted )
			.Select( e => (DateOnly?)e.FirstDate ).FirstOrDefaultAsync( token );
		if ( existing is { } seeded ) return seeded;

		var now = ClubTime.Now( TimeProvider.System );
		var date = DateOnly.FromDateTime( now );
		var occupied = await db.BookingSlots.Where( s => s.Date == date && s.Court.SiteId == site.Id ).Select( s => s.Slot ).Distinct().ToListAsync( token );
		var hours = ( await SiteHours.LoadAsync( db, date, date ) ).For( site.Id, date );
		var start = Enumerable.Range( 0, 47 ).Except( occupied )
			.Select( slot => TimeOnly.MinValue.AddMinutes( slot * 30 ) )
			.OrderByDescending( t => hours.Covers( t, t.AddMinutes( 30 ) ) )
			.ThenBy( t => Math.Abs( ( t.ToTimeSpan() - TimeSpan.FromHours( 8 ) ).TotalMinutes ) ).First();
		var end = start.AddMinutes( 30 );
		var court = await db.Courts.Where( c => c.SiteId == site.Id && c.Active ).OrderBy( c => c.Number ).FirstAsync( token );
		var rate = await db.CourtRates.FirstAsync( r => r.SiteId == site.Id && !r.IsDeleted && r.Kind == CourtRateKind.Standard, token );
		var guest = await db.BookingPlayers.Where( p => p.Booking.SiteId == site.Id && p.Booking.CreatedBy == "import" && !p.IsMember )
			.OrderBy( p => p.Id ).Select( p => p.Member ).FirstAsync( token );
		var segment = new BookingSegment { Court = court, Start = start, End = end };
		segment.FillSlots( date );
		db.Bookings.Add( new Booking {
			Site = site, Date = date, Start = start, End = end, Type = BookingType.Reservation, Segments = [ segment ],
			BallMachine = true, BallMachineFeeCents = site.BallMachineFeeCents, Notes = "Sample reservation left in closed time.", CreatedAt = now, CreatedBy = "import",
			Players = [ new BookingPlayer { Member = guest, Name = $"{guest.FirstName} {guest.LastName}", CourtRate = rate,
				RateCents = rate.HourlyCents ?? 0, GuestFeeCents = site.GuestFeeCents ?? 0, Sort = 1 } ]
		} );
		db.SiteExceptions.Add( new SiteException { Site = site, FirstDate = date, LastDate = date, Opens = start, Closes = end, Kind = SiteExceptionKind.Closed, Reason = Reason } );
		await db.SaveChangesAsync( token );
		await transaction.CommitAsync( token );
		return date;
	}
}
