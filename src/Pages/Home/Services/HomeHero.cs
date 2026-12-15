using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Courts;
using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.Home;

/// <summary>The home hero: a photo from the current season site's Hero Photos and a panel per site, that site first (RTC-01).</summary>
public static class HomeHero
{
	/// <summary>A site's courts page is linked once it has open hours within this many days (RTC-04).</summary>
	public const int CourtsLeadDays = 14;

	/// <summary>How far ahead a closed site's reopening is looked for.</summary>
	public const int LookAheadDays = 366;

	/// <param name="Status">"Open today 8:00am-10:00pm", "Closed for the season · reopens May 16".</param>
	/// <param name="Columns">The 60-min and 90-min columns; empty when the site is closed today.</param>
	/// <param name="CourtsPath">The site's courts page, app-relative; null when it has no open hours in the next <see cref="CourtsLeadDays"/> days.</param>
	/// <param name="CourtsFrom">With no <paramref name="CourtsPath"/>, the day it gets one; null when no reopening is known.</param>
	/// <param name="Detail">The address's first line and the current junior session or season.</param>
	/// <param name="OffSeason">Closed for the season: Home leaves the panel out.</param>
	/// <param name="DropIns">Upcoming Drop Ins under the lines; null when the site is closed today.</param>
	public sealed record Panel( string Code, string Name, bool IsOpen, string? Phone, string? PhoneHref, string? MapUrl, string Status, IReadOnlyList<Availability.Column> Columns, string? CourtsPath, DateOnly? CourtsFrom, string Detail, bool OffSeason = false, UpcomingDropIns.View? DropIns = null );

	/// <param name="PhotoUrl">App-relative; null when the site's Hero Photos list is empty.</param>
	/// <param name="CourtsPath">The current season site's courts page, for the hero's button.</param>
	/// <param name="PhotoFocus">The photo's <see cref="MediaFile.Focus"/>.</param>
	public sealed record View( string? PhotoUrl, string CourtsPath, IReadOnlyList<Panel> Panels, int? PhotoFocus = null );

	/// <param name="sites">The current season's site first.</param>
	/// <param name="hours">Covering today to <see cref="LookAheadDays"/> ahead.</param>
	/// <param name="staff">Signed in with the Bookings policy: drop-ins offer Record Who Showed Up.</param>
	/// <param name="memberId">A signed-in member (not staff): drop-ins offer I Am Coming or I Have to Cancel; null for anyone else.</param>
	public static async Task<View> LoadAsync( RtcDbContext db, IReadOnlyList<Site> sites, SiteHours hours, IReadOnlyList<SiteProgram> programs, DateTime now, bool staff = false, int? memberId = null )
	{
		var today = DateOnly.FromDateTime( now );
		var current = sites[ 0 ];

		var photos = await db.Photos.AsNoTracking()
			.Where( p => p.List == PhotoList.Hero && p.SiteId == current.Id && p.Active )
			.Select( p => new { p.MediaFile.FilePath, p.MediaFile.Focus } )
			.ToListAsync();
		var photo = photos.Count == 0 ? null : photos[ Random.Shared.Next( photos.Count ) ];

		var seasons = await db.SiteSeasons.AsNoTracking().Where( s => s.LastDate >= today ).OrderBy( s => s.FirstDate ).ToListAsync();
		var panels = new List<Panel>();

		foreach ( var site in sites )
		{
			var day = hours.For( site.Id, today );
			var reopens = day.IsOpen ? today : NextOpen( hours, site.Id, today );
			var courtsFrom = reopens?.AddDays( -CourtsLeadDays );
			var courtDay = day.IsOpen ? await CourtDay.LoadAsync( db, site, today ) : null;

			panels.Add( new Panel(
				site.Code,
				site.Name,
				day.IsOpen,
				site.Phone,
				PublicLayout.PhoneHref( site.Phone ),
				site.MapUrl,
				Status( day, reopens is { } date ? hours.For( site.Id, date ) : null, today ),
				courtDay is null ? [] : Availability.Columns( courtDay, TimeOnly.FromDateTime( now ) ),
				courtsFrom <= today ? CourtsPath( site.Code ) : null,
				courtsFrom > today ? courtsFrom : null,
				Detail( site, day.InSeason, seasons.FirstOrDefault( s => s.SiteId == site.Id ), programs, today ),
				!day.InSeason,
				courtDay is null ? null : await DropInsAsync( db, site, courtDay, now, staff, memberId )
			) );
		}

		return new View(
			photo is null ? null : $"~/{photo.FilePath}",
			CourtsPath( current.Code ),
			panels,
			photo?.Focus
		);
	}

	public static string CourtsPath( string siteCode ) => $"~/courts/{siteCode}";

	private static async Task<UpcomingDropIns.View> DropInsAsync( RtcDbContext db, Site site, CourtDay day, DateTime now, bool staff, int? memberId )
	{
		var member = !staff && memberId is { } id ? await MemberBookings.StatusAsync( db, site, id, now ) : null;
		var items = member is null ? CourtSchedule.Public( day ) : await MemberBookings.ItemsAsync( db, day, site, member, now );
		var dropIns = UpcomingDropIns.For( day, items, TimeOnly.FromDateTime( now ), staff );

		return new UpcomingDropIns.View( site.Code, dropIns, staff || member is not null ? null : PublicLayout.PhoneHref( site.Phone ) );
	}

	public static DateOnly? NextOpen( SiteHours hours, int siteId, DateOnly today )
	{
		for ( var date = today.AddDays( 1 ); date <= today.AddDays( LookAheadDays ); date = date.AddDays( 1 ) )
		{
			if ( hours.For( siteId, date ).IsOpen ) return date;
		}

		return null;
	}

	/// <param name="reopens">The day it next opens; null when none is known.</param>
	public static string Status( SiteHours.Day day, SiteHours.Day? reopens, DateOnly today )
	{
		if ( day.IsOpen ) return $"Open today {SiteHours.Format( day.Ranges )}";

		var closed = day.InSeason ? "Closed today" : "Closed for the season";
		if ( reopens is null ) return closed;

		var when = ( reopens.Date.DayNumber - today.DayNumber ) switch
		{
			1 => $"tomorrow {SiteHours.Clock( reopens.Ranges[ 0 ].Opens )}",
			< 7 => $"{reopens.Date:dddd} {SiteHours.Clock( reopens.Ranges[ 0 ].Opens )}",
			_ => $"{reopens.Date:MMM d}"
		};

		return $"{closed} · reopens {when}";
	}

	private static string Detail( Site site, bool inSeason, SiteSeason? nextSeason, IReadOnlyList<SiteProgram> programs, DateOnly today )
	{
		var sessions = programs
			.Where( p => p.SiteId == site.Id && p.Group == ProgramGroup.Junior )
			.SelectMany( p => p.Schedules.SelectMany( s => s.Sessions ) )
			.Where( s => s.Ranges.Count > 0 )
			.Select( s => new { s.Name, First = s.Ranges.Min( r => r.First ), Last = s.Ranges.Max( r => r.Last ) } )
			.ToList();

		var running = sessions.Where( s => s.First <= today && s.Last >= today ).MinBy( s => s.First );
		var next = sessions.Where( s => s.First > today ).MinBy( s => s.First );

		var note = running is not null ? $"Junior {running.Name} runs {running.First:MMM d} - {running.Last:MMM d}"
			: !inSeason && nextSeason is not null ? $"Season {nextSeason.FirstDate:MMM d} - {nextSeason.LastDate:MMM d}"
			: next is not null ? $"Junior {next.Name} starts {next.First:MMM d}"
			: null;

		var address = site.Address?.Split( '\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries ).FirstOrDefault();

		return string.Join( " · ", new[] { address, note }.Where( part => !string.IsNullOrEmpty( part ) ) );
	}
}
