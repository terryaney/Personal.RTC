using Microsoft.EntityFrameworkCore;

namespace Rtc.Import.Tables;

internal static class BookingClosureDemo
{
	private const string Reason = "Indoor maintenance (Bookings CSV demo)";

	internal static async Task<IReadOnlyList<DateOnly>> SeedAsync( RtcDbContext db, CancellationToken token )
	{
		await using var transaction = await db.Database.BeginTransactionAsync( token );
		var site = await db.Sites.SingleAsync( s => s.Code == "indoor", token );
		var now = ClubTime.Now( TimeProvider.System );
		var today = DateOnly.FromDateTime( now );
		var tomorrow = today.AddDays( 1 );
		var seeded = await db.SiteExceptions.Where( e => e.SiteId == site.Id && e.Reason == Reason && !e.IsDeleted
			&& ( e.FirstDate == today || e.FirstDate == tomorrow ) ).Select( e => e.FirstDate ).ToListAsync( token );
		var courts = await db.Courts.Where( c => c.SiteId == site.Id && c.Active ).ToListAsync( token );
		var hours = await SiteHours.LoadAsync( db, today, tomorrow );
		var rate = await db.CourtRates.FirstAsync( r => r.SiteId == site.Id && !r.IsDeleted && r.Kind == CourtRateKind.Standard, token );
		var guest = await db.BookingPlayers.Where( p => p.Booking.SiteId == site.Id && p.Booking.CreatedBy == "import" && !p.IsMember )
			.OrderBy( p => p.Id ).Select( p => p.Member ).FirstAsync( token );
		DateOnly[] dates = [ today, tomorrow ];
		foreach ( var date in dates.Except( seeded ) )
		{
			var slots = await db.BookingSlots.Where( s => s.Date == date && s.Court.SiteId == site.Id )
				.Select( s => new { s.CourtId, s.Slot } ).ToListAsync( token );
			var occupied = slots.Select( s => ( s.CourtId, s.Slot ) ).ToHashSet();
			var occupiedTimes = slots.Select( s => s.Slot ).ToHashSet();
			var day = hours.For( site.Id, date );
			var (court, start, end) = ( from candidate in courts
				from slot in Enumerable.Range( 0, 47 )
				where !occupied.Contains( ( candidate.Id, slot ) )
				let slotStart = TimeOnly.MinValue.AddMinutes( slot * 30 )
				let slotEnd = slotStart.AddMinutes( 30 )
				orderby occupiedTimes.Contains( slot ), day.Covers( slotStart, slotEnd ) descending, Math.Abs( slot - 16 ), candidate.Number
				select ( candidate, slotStart, slotEnd ) ).First();
			var segment = new BookingSegment { Court = court, Start = start, End = end };
			segment.FillSlots( date );
			db.Bookings.Add( new Booking {
				Site = site, Date = date, Start = start, End = end, Type = BookingType.Reservation, Segments = [ segment ],
				BallMachine = true, BallMachineFeeCents = site.BallMachineFeeCents, Notes = "Sample reservation left in closed time.", CreatedAt = now, CreatedBy = "import",
				Players = [ new BookingPlayer { Member = guest, Name = $"{guest.FirstName} {guest.LastName}", CourtRate = rate,
					RateCents = rate.HourlyCents ?? 0, GuestFeeCents = site.GuestFeeCents ?? 0, Sort = 1 } ]
			} );
			db.SiteExceptions.Add( new SiteException { Site = site, FirstDate = date, LastDate = date, Opens = start, Closes = end, Kind = SiteExceptionKind.Closed, Reason = Reason } );
		}
		await db.SaveChangesAsync( token );
		await transaction.CommitAsync( token );
		return dates;
	}
}
