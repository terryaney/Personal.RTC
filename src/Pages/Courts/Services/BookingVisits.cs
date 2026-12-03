using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Courts;

public static class BookingVisits
{
	public static IQueryable<BookingPlayer> Query( RtcDbContext db, DateTime now )
	{
		var today = DateOnly.FromDateTime( now );
		var clock = TimeOnly.FromDateTime( now );
		// SQLite's EF provider cannot translate TimeOnly.Hour; SQL keeps the hour checks and paging in the database.
		var closedSlots = db.BookingSlots.FromSqlRaw( """
			WITH openings AS (
				SELECT slot.Id AS SlotId,
					CAST(strftime('%H', e.Opens) AS INTEGER) * 60 + CAST(strftime('%M', e.Opens) AS INTEGER) AS Opens,
					CAST(strftime('%H', e.Closes) AS INTEGER) * 60 + CAST(strftime('%M', e.Closes) AS INTEGER) AS Closes
				FROM BookingSlot slot JOIN Court court ON court.Id = slot.CourtId
				JOIN SiteException e ON e.SiteId = court.SiteId AND e.IsDeleted = 0
					AND e.FirstDate <= slot.Date AND e.LastDate >= slot.Date AND e.Kind IN ('Extra', 'Special')
				WHERE e.Opens IS NOT NULL AND e.Closes IS NOT NULL AND (e.Kind = 'Extra' OR NOT EXISTS (
					SELECT 1 FROM SiteException newer WHERE newer.SiteId = e.SiteId AND newer.IsDeleted = 0 AND newer.Kind = 'Special'
					AND newer.FirstDate <= slot.Date AND newer.LastDate >= slot.Date AND newer.Opens IS NOT NULL AND newer.Closes IS NOT NULL AND newer.Id > e.Id
				))
				UNION ALL
				SELECT slot.Id,
					CAST(strftime('%H', h.Opens) AS INTEGER) * 60 + CAST(strftime('%M', h.Opens) AS INTEGER),
					CAST(strftime('%H', h.Closes) AS INTEGER) * 60 + CAST(strftime('%M', h.Closes) AS INTEGER)
				FROM BookingSlot slot JOIN Court court ON court.Id = slot.CourtId
				JOIN SiteSeason season ON season.SiteId = court.SiteId AND season.FirstDate <= slot.Date AND season.LastDate >= slot.Date
				JOIN SeasonHours h ON h.SeasonId = season.Id AND h.Weekday = CAST(strftime('%w', slot.Date) AS INTEGER)
				WHERE NOT EXISTS (
					SELECT 1 FROM SiteException e WHERE e.SiteId = court.SiteId AND e.IsDeleted = 0
					AND e.FirstDate <= slot.Date AND e.LastDate >= slot.Date AND e.Kind = 'Special' AND e.Opens IS NOT NULL AND e.Closes IS NOT NULL
				)
			)
			SELECT slot.* FROM BookingSlot slot JOIN Court court ON court.Id = slot.CourtId
			WHERE EXISTS (
				SELECT 1 FROM SiteException e WHERE e.SiteId = court.SiteId AND e.IsDeleted = 0
				AND e.FirstDate <= slot.Date AND e.LastDate >= slot.Date AND e.Kind = 'Closed'
				AND (e.Opens IS NULL OR e.Closes IS NULL OR
					CAST(strftime('%H', e.Opens) AS INTEGER) * 60 + CAST(strftime('%M', e.Opens) AS INTEGER) < (slot.Slot + 1) * 30
					AND CAST(strftime('%H', e.Closes) AS INTEGER) * 60 + CAST(strftime('%M', e.Closes) AS INTEGER) > slot.Slot * 30)
			) OR NOT EXISTS (
				SELECT 1 FROM openings o WHERE o.SlotId = slot.Id AND o.Opens <= slot.Slot * 30 AND o.Closes > slot.Slot * 30
			) OR EXISTS (
				SELECT 1 FROM openings o WHERE o.SlotId = slot.Id AND o.Closes > slot.Slot * 30 AND o.Closes < (slot.Slot + 1) * 30
				AND NOT EXISTS (
					SELECT 1 FROM openings following WHERE following.SlotId = slot.Id AND following.Opens <= o.Closes AND following.Closes > o.Closes
				)
			)
			""" );

		return db.BookingPlayers.AsNoTracking().Where( p =>
			( p.Booking.Type == BookingType.Reservation || p.Booking.Type == BookingType.PrivateLesson || p.Booking.Type == BookingType.Program )
			&& p.Booking.CancelledAt == null && !p.Booking.MovedInside
			&& p.Booking.Date <= today && ( p.Booking.Date < today || p.Booking.Start <= clock )
			&& p.Booking.Segments.Any( s => s.Slots.Any() )
			&& !closedSlots.Any( slot => slot.BookingSegment.BookingId == p.BookingId )
		);
	}
}
