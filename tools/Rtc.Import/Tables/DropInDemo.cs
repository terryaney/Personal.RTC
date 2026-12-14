using Microsoft.EntityFrameworkCore;

namespace Rtc.Import.Tables;

internal static class DropInDemo
{
	private const string Name = "John's 4.5 Group (Demo)";
	private const string Slug = "johns-45-group-demo";
	private static readonly int[] CourtNumbers = [ 4, 5 ];

	/// <param name="keepFree">When given, also receives the booked court slots, so the sample bookings leave them alone.</param>
	internal static async Task<int> SeedAsync( RtcDbContext db, CancellationToken token, ISet<(int CourtId, DateOnly Date, int Slot)>? keepFree = null )
	{
		await using var transaction = await db.Database.BeginTransactionAsync( token );
		var source = await db.SitePrograms.AsNoTracking().SingleAsync( p => p.Site.Code == "indoor" && p.Slug == "live-ball-games" && !p.IsDeleted, token );
		if ( await db.SitePrograms.AnyAsync( p => p.SiteId == source.SiteId && p.Slug == Slug, token ) ) return 0;

		var original = source.Schedules.Single().Hours.SelectMany( h => h.Cells ).SelectMany( c => c.Times ).Single();
		var start = new TimeOnly( 17, 30 );
		var end = start.Add( original.End - original.Start );
		var program = new SiteProgram
		{
			SiteId = source.SiteId, Slug = Slug, Name = Name, Group = source.Group, Active = true,
			Sort = 1 + await db.SitePrograms.Where( p => p.SiteId == source.SiteId && p.Group == source.Group ).MaxAsync( p => p.Sort, token ),
			Lede = source.Lede, Notes = source.Notes, PriceUnit = source.PriceUnit, PriceCents = source.PriceCents,
			PublicPriceCents = source.PublicPriceCents, Membership = source.Membership, RecordDropInNames = true, MaxDropIns = 8, Hidden = true,
			Levels = [ .. source.Levels.Select( l => l with { Name = l.Name == source.Name ? Name : l.Name } ) ],
			Schedules = [ source.Schedules.Single() with { Hours = [ new HoursRow { Days = [ DayOfWeek.Tuesday ],
				Cells = [ new HoursCell { LevelKey = source.Levels.Single().Key, Times = [ new TimeRange { Start = start, End = end } ] } ] } ] } ]
		};
		program.Rekey();
		db.SitePrograms.Add( program );
		var now = ClubTime.Now( TimeProvider.System );
		var today = DateOnly.FromDateTime( now );
		var seasons = await db.SiteSeasons.Where( s => s.SiteId == source.SiteId && s.LastDate >= today ).OrderBy( s => s.FirstDate ).ToListAsync( token );
		var courts = await db.Courts.Where( c => c.SiteId == source.SiteId && CourtNumbers.Contains( c.Number ) && c.Active ).ToListAsync( token );
		var courtIds = courts.Select( c => c.Id ).ToList();
		var count = 0;
		foreach ( var season in seasons )
		{
			var first = season.FirstDate > today ? season.FirstDate : today;
			var hours = await SiteHours.LoadAsync( db, first, season.LastDate );
			BookingSeries? series = null;
			for ( var date = first; date <= season.LastDate; date = date.AddDays( 1 ) )
			{
				if ( date.DayOfWeek != DayOfWeek.Tuesday || !hours.For( source.SiteId, date ).Ranges.Any( h => h.Opens <= start && end <= h.Closes ) ) continue;
				if ( await db.BookingSlots.AnyAsync( s => courtIds.Contains( s.CourtId ) && s.Date == date && s.Slot * 30 < end.Hour * 60 + end.Minute && ( s.Slot + 1 ) * 30 > start.Hour * 60 + start.Minute, token ) ) continue;
				if ( keepFree is not null )
				{
					var from = ( start.Hour * 60 + start.Minute ) / BookingSegment.SlotMinutes;
					var until = ( end.Hour * 60 + end.Minute + BookingSegment.SlotMinutes - 1 ) / BookingSegment.SlotMinutes;
					foreach ( var id in courtIds )
					{
						for ( var slot = from; slot < until; slot++ ) keepFree.Add( ( id, date, slot ) );
					}
				}
				series ??= new BookingSeries { SiteId = source.SiteId, FirstDate = date, Start = start, End = end, Type = BookingType.Program, SiteProgram = program, ProgramName = Name, Weekdays = RateDays.Tuesday, CreatedAt = now, CreatedBy = "import" };
				series.LastDate = date;
				var booking = new Booking { SiteId = source.SiteId, Date = date, Start = start, End = end, Type = BookingType.Program, Series = series, SiteProgram = program, ProgramName = Name, CreatedAt = now, CreatedBy = "import" };
				foreach ( var court in courts )
				{
					var segment = new BookingSegment { Booking = booking, Court = court, Start = start, End = end };
					segment.FillSlots( date );
					booking.Segments.Add( segment );
				}
				db.Bookings.Add( booking );
				count++;
			}
		}
		await db.SaveChangesAsync( token );
		await transaction.CommitAsync( token );
		return count;
	}
}
