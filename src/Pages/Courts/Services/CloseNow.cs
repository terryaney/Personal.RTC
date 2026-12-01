using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.History;
using Rtc.Web.Pages.Admin.Seasons;

namespace Rtc.Web.Pages.Courts;

/// <summary>Close Now on the staff courts page: closes the site from the current half hour to the end of today, and Reopen undoes it (RTC-04 "Emergency close"). Bookings in that time aren't cancelled.</summary>
public static class CloseNow
{
	/// <param name="Say">"Reservation, Court 2, 4pm-5pm".</param>
	/// <param name="Tell">As <see cref="BookingClose.Tell"/> words it.</param>
	public sealed record Affected( string Say, IReadOnlyList<string> Tell );

	/// <param name="From">"3:30pm".</param>
	/// <param name="Until">"10pm".</param>
	public sealed record Plan( string From, string Until, IReadOnlyList<Affected> Bookings );

	public sealed record Input( string? Reason );

	/// <returns>What Close Now would close and the bookings in that time; null when the site has no open time left today.</returns>
	public static async Task<Plan?> PlanAsync( RtcDbContext db, Site site, DateTime now )
	{
		if ( await WindowAsync( db, site, now ) is not { } window ) return null;

		var ( from, until ) = window;
		var today = DateOnly.FromDateTime( now );
		var courts = await db.Courts.AsNoTracking().Where( c => c.SiteId == site.Id && c.Active ).Select( c => c.Number ).ToListAsync();
		var effects = await BookingClose.FindAsync( db, site.Id, today, from, until, courts, null );

		return new Plan(
			Availability.Short( from ),
			Availability.Short( until ),
			[ .. effects.Where( e => e.Booking.Type != BookingType.Closed ).Select( e => new Affected( e.Say, BookingClose.Tell( e.Booking ) ) ) ]
		);
	}

	/// <returns>Why it couldn't close; null once closed.</returns>
	public static async Task<string?> CloseAsync( RtcDbContext db, Site site, Input input, string staff, DateTime now )
	{
		var reason = input.Reason?.Trim() ?? "";
		if ( reason.Length is 0 or > BookingSave.TextLimit ) return $"Enter a reason, up to {BookingSave.TextLimit} characters.";

		if ( await WindowAsync( db, site, now ) is not { } window ) return "The site has no open time left today.";

		var ( from, until ) = window;
		var today = DateOnly.FromDateTime( now );
		var exception = new SiteException
		{
			SiteId = site.Id,
			Kind = SiteExceptionKind.Closed,
			FirstDate = today,
			LastDate = today,
			Opens = Time( from ),
			Closes = Time( until ),
			Reason = reason,
			IsCloseNow = true
		};

		db.SiteExceptions.Add( exception );
		await db.SaveChangesAsync();

		ContentHistoryWriter.AddCreated( db, exception, Admin.Seasons.IndexModel.Title, ScheduleExceptionModel.CrumbFor( exception ), staff, now );
		await db.SaveChangesAsync();

		return null;
	}

	/// <returns>False when the site wasn't closed with Close Now today.</returns>
	public static async Task<bool> ReopenAsync( RtcDbContext db, Site site, string staff, DateTime now )
	{
		var today = DateOnly.FromDateTime( now );
		var closed = await db.SiteExceptions.Where( e => e.SiteId == site.Id && e.IsCloseNow && !e.IsDeleted && e.FirstDate == today ).ToListAsync();

		if ( closed.Count == 0 ) return false;

		foreach ( var exception in closed )
		{
			exception.IsDeleted = true;
			ContentHistoryWriter.AddChanges( db, exception, Admin.Seasons.IndexModel.Title, ScheduleExceptionModel.CrumbFor( exception ), staff, now, HistoryAction.Deleted );
		}

		await db.SaveChangesAsync();

		return true;
	}

	public static Task<bool> IsClosedAsync( RtcDbContext db, int siteId, DateOnly today ) =>
		db.SiteExceptions.AnyAsync( e => e.SiteId == siteId && e.IsCloseNow && !e.IsDeleted && e.FirstDate == today );

	/// <returns>From the current half hour to today's last closing, in minutes after midnight; null with no open time left.</returns>
	private static async Task<(int From, int Until)?> WindowAsync( RtcDbContext db, Site site, DateTime now )
	{
		var today = DateOnly.FromDateTime( now );
		var day = ( await SiteHours.LoadAsync( db, today, today ) ).For( site.Id, today );
		var from = BookingDialog.CurrentSlot( now );
		var left = day.Ranges.Where( r => Minutes( r.Closes ) > from ).ToList();

		if ( left.Count == 0 ) return null;

		return ( Math.Max( from, Minutes( left[ 0 ].Opens ) ), left.Max( r => Minutes( r.Closes ) ) );
	}

	private static TimeOnly Time( int minutes ) => new( minutes / 60 % 24, minutes % 60 );

	private static int Minutes( TimeOnly time ) => time.Hour * 60 + time.Minute;
}
