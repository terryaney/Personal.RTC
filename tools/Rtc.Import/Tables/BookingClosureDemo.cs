using Microsoft.EntityFrameworkCore;

namespace Rtc.Import.Tables;

internal static class BookingClosureDemo
{
	private const string Reason = "Court maintenance";

	/// <summary>The club presentation's day, when bookings can be made (Terry, 2026-12-13).</summary>
	internal static readonly DateOnly DemoDate = new( 2026, 12, 15 );

	/// <summary>The day after the presentation, closed 8:00-9:00am over a sample reservation (Terry, 2026-12-13).</summary>
	private static readonly DateOnly ClosureDate = DemoDate.AddDays( 1 );

	private static readonly TimeOnly Opens = new( 8, 0 );
	private static readonly TimeOnly Closes = new( 9, 0 );
	private static readonly TimeOnly GuestStart = new( 10, 0 );

	/// <summary>Presentation demo: reservations in later weeks of Drill and Play Session 4 (Tue Court 3, Wed Court 4), so Schedule Session lists conflicts while the first week's courts stay open to pick (Terry, 2026-12-14).</summary>
	private static readonly (DateOnly Date, int Court)[] Conflicts = [ ( new( 2027, 1, 19 ), 3 ), ( new( 2027, 1, 27 ), 4 ) ];
	private static readonly TimeOnly ConflictStart = new( 18, 0 );

	/// <returns>The closure's date.</returns>
	internal static async Task<IReadOnlyList<DateOnly>> SeedAsync( RtcDbContext db, CancellationToken token )
	{
		await using var transaction = await db.Database.BeginTransactionAsync( token );
		var site = await db.Sites.SingleAsync( s => s.Code == "indoor", token );
		if ( await db.SiteExceptions.AnyAsync( e => e.SiteId == site.Id && e.Reason == Reason && e.FirstDate == ClosureDate, token ) ) return [ ClosureDate ];

		var now = ClubTime.Now( TimeProvider.System );
		var courts = await db.Courts.Where( c => c.SiteId == site.Id && c.Active ).OrderBy( c => c.Number ).ToListAsync( token );
		var rate = await db.CourtRates.FirstAsync( r => r.SiteId == site.Id && !r.IsDeleted && r.Kind == CourtRateKind.Standard, token );
		var guests = await db.BookingPlayers.Where( p => p.Booking.SiteId == site.Id && p.Booking.CreatedBy == "import" && !p.IsMember )
			.Select( p => p.Member ).Distinct().OrderBy( m => m.Id ).Take( 3 ).ToListAsync( token );
		var member = await db.BookingPlayers.Where( p => p.Booking.SiteId == site.Id && p.Booking.CreatedBy == "import" && p.IsMember )
			.Select( p => p.Member ).OrderBy( m => m.Id ).FirstAsync( token );

		async Task AddAsync( DateOnly date, TimeOnly start, Member player, bool machine, string notes, int? courtNumber = null, bool isMember = false )
		{
			var end = start.AddHours( 1 );
			var slot = ( start.Hour * 60 + start.Minute ) / 30;
			var occupied = ( await db.BookingSlots.Where( s => s.Date == date && s.Court.SiteId == site.Id ).Select( s => new { s.CourtId, s.Slot } ).ToListAsync( token ) )
				.Select( s => ( s.CourtId, s.Slot ) ).ToHashSet();
			var court = courts.First( c => ( courtNumber is null || c.Number == courtNumber ) && !occupied.Contains( ( c.Id, slot ) ) && !occupied.Contains( ( c.Id, slot + 1 ) ) );
			var segment = new BookingSegment { Court = court, Start = start, End = end };
			segment.FillSlots( date );

			db.Bookings.Add( new Booking {
				Site = site, Date = date, Start = start, End = end, Type = BookingType.Reservation, Segments = [ segment ],
				BallMachine = machine, BallMachineFeeCents = machine ? site.BallMachineFeeCents : null, Notes = notes, CreatedAt = now, CreatedBy = "import",
				Players = [ new BookingPlayer { Member = player, Name = $"{player.FirstName} {player.LastName}", IsMember = isMember, CourtRate = rate,
					RateCents = rate.HourlyCents ?? 0, GuestFeeCents = isMember ? 0 : site.GuestFeeCents ?? 0, Sort = 1 } ]
			} );
			await db.SaveChangesAsync( token );
		}

		guests[ 0 ].Phone ??= "507-555-0142";
		await AddAsync( ClosureDate, Opens, guests[ 0 ], true, "Sample reservation left in closed time." );
		await AddAsync( ClosureDate, GuestStart, guests[ 1 % guests.Count ], false, "Sample guest fee to collect." );
		await AddAsync( DemoDate, GuestStart, guests[ 2 % guests.Count ], false, "Sample guest fee to collect." );
		foreach ( var (date, court) in Conflicts )
			await AddAsync( date, ConflictStart, member, false, "Demo: conflicts with Drill and Play Session 4.", court, true );
		db.SiteExceptions.Add( new SiteException { Site = site, FirstDate = ClosureDate, LastDate = ClosureDate, Opens = Opens, Closes = Closes, Kind = SiteExceptionKind.Closed, Reason = Reason } );

		await db.SaveChangesAsync( token );
		await transaction.CommitAsync( token );
		return [ ClosureDate ];
	}
}
