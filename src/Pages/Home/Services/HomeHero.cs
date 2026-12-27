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
	/// <param name="Address">The address's first line; null with none.</param>
	/// <param name="Sessions">The running junior sessions, one line per session: "Quickstart Session 3 runs Nov 9 - Dec 19"; else the next season or session; empty for none.</param>
	/// <param name="OffSeason">Closed for the season: Home leaves the panel out.</param>
	/// <param name="DropIns">Upcoming Drop Ins under the lines, or Today's Drop Ins for staff; null when the site is out of season.</param>
	/// <param name="Mine">A signed-in member's upcoming bookings at the site; empty for anyone else.</param>
	/// <param name="CourtsHidden">Court availability is turned off for this visitor: the lines say it's coming soon.</param>
	public sealed record Panel( string Code, string Name, bool IsOpen, string? Phone, string? PhoneHref, string? MapUrl, string Status, IReadOnlyList<Availability.Column> Columns, string? CourtsPath, DateOnly? CourtsFrom, string? Address, IReadOnlyList<string> Sessions, bool OffSeason = false, UpcomingDropIns.View? DropIns = null, IReadOnlyList<MemberBookings.Mine>? Mine = null, bool CourtsHidden = false );

	/// <param name="PhotoUrl">App-relative; null when the site's Hero Photos list is empty.</param>
	/// <param name="CourtsPath">The current season site's courts page, for the hero's button; null when court availability is turned off for this visitor.</param>
	/// <param name="PhotoFocus">The photo's <see cref="MediaFile.Focus"/>.</param>
	/// <param name="StaffActions">Staff who make bookings: today's Staff Actions Needed rows at the current season's site, for the button's badge; null for anyone else.</param>
	public sealed record View( string? PhotoUrl, string? CourtsPath, IReadOnlyList<Panel> Panels, int? PhotoFocus = null, int? StaffActions = null );

	/// <param name="sites">The current season's site first.</param>
	/// <param name="hours">Covering today to <see cref="LookAheadDays"/> ahead.</param>
	/// <param name="staff">Signed in with the Bookings policy: drop-ins offer Record Who Showed Up.</param>
	/// <param name="memberId">A signed-in member (not staff): drop-ins offer I Am Coming or I Have to Cancel; null for anyone else.</param>
	/// <param name="bookingsOf">Whose My Bookings the panels list: a signed-in member, or staff who are also members; null lists none.</param>
	/// <param name="courts">False when court availability is turned off for this visitor (<see cref="RtcOptions.ShowsCourts"/>).</param>
	public static async Task<View> LoadAsync( RtcDbContext db, IReadOnlyList<Site> sites, SiteHours hours, IReadOnlyList<SiteProgram> programs, DateTime now, bool staff = false, int? memberId = null, int? bookingsOf = null, bool courts = true )
	{
		if ( !courts ) memberId = bookingsOf = null;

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
			var courtDay = courts && day.IsOpen ? await CourtDay.LoadAsync( db, site, today ) : null;

			panels.Add( new Panel(
				site.Code,
				site.Name,
				day.IsOpen,
				site.Phone,
				PublicLayout.PhoneHref( site.Phone ),
				site.MapUrl,
				Status( day, reopens is { } date ? hours.For( site.Id, date ) : null, today ),
				courtDay is null ? [] : Availability.Columns( courtDay, TimeOnly.FromDateTime( now ) ),
				courts && courtsFrom <= today ? CourtsPath( site.Code ) : null,
				courts && courtsFrom > today ? courtsFrom : null,
				site.Address?.Split( '\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries ).FirstOrDefault(),
				Sessions( site, day.InSeason, seasons.FirstOrDefault( s => s.SiteId == site.Id ), programs, today ),
				!day.InSeason,
				day.InSeason ? await DropInsAsync( db, site, now, staff, memberId, courts ) : null,
				bookingsOf is { } member && day.InSeason ? await MemberBookings.MineAsync( db, [ site ], site.Id, member, now ) : null,
				!courts
			) );
		}

		return new View(
			photo is null ? null : $"~/{photo.FilePath}",
			courts ? CourtsPath( current.Code ) : null,
			panels,
			photo?.Focus,
			staff ? await PaymentNeeded.StaffActionsAsync( db, current.Id, today ) : null
		);
	}

	public static string CourtsPath( string siteCode ) => $"~/courts/{siteCode}";

	private static async Task<UpcomingDropIns.View> DropInsAsync( RtcDbContext db, Site site, DateTime now, bool staff, int? memberId, bool courts )
	{
		if ( staff ) return await UpcomingDropIns.TodayAsync( db, site, now );

		var member = memberId is { } id ? await MemberBookings.StatusAsync( db, site, id, now ) : null;

		var view = await UpcomingDropIns.UpcomingAsync( db, site, now, member, member is null ? PublicLayout.PhoneHref( site.Phone ) : null );

		return courts ? view : view with { Items = [ .. view.Items.Select( i => i with { Spots = "" } ) ] };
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

	private static IReadOnlyList<string> Sessions( Site site, bool inSeason, SiteSeason? nextSeason, IReadOnlyList<SiteProgram> programs, DateOnly today )
	{
		var sessions = programs
			.Where( p => p.SiteId == site.Id && p.Group == ProgramGroup.Junior )
			.SelectMany( p => p.Schedules.SelectMany( s => s.Sessions )
				.Where( s => s.Ranges.Count > 0 )
				.Select( s => new Run( p, s.Name, s.Ranges.Min( r => r.First ), s.Ranges.Max( r => r.Last ) ) ) )
			.ToList();
		var juniors = sessions.Select( s => s.Program.Id ).Distinct().Count();

		var running = sessions.Where( s => s.First <= today && s.Last >= today ).ToList();
		if ( running.Count > 0 ) return Lines( running, juniors, s => $"runs {s.First:MMM d} - {s.Last:MMM d}" );

		if ( !inSeason && nextSeason is not null ) return [ $"Season {nextSeason.FirstDate:MMM d} - {nextSeason.LastDate:MMM d}" ];

		var next = sessions.Where( s => s.First > today ).ToList();
		if ( next.Count == 0 ) return [];

		var first = next.Min( s => s.First );
		return Lines( [ .. next.Where( s => s.First == first ) ], juniors, s => $"starts {s.First:MMM d}" );
	}

	private sealed record Run( SiteProgram Program, string Name, DateOnly First, DateOnly Last );

	/// <param name="juniors">The site's junior programs with sessions: one line naming them all says "Junior".</param>
	/// <returns>One line per session name and dates: "Quickstart Session 3 runs ...", "JD &amp; APD Session 2 runs ...".</returns>
	private static IReadOnlyList<string> Lines( IReadOnlyList<Run> runs, int juniors, Func<Run, string> when )
	{
		var groups = runs
			.GroupBy( r => ( r.Name, r.First, r.Last ) )
			.Select( g => ( Run: g.First(), Programs: g.Select( r => r.Program ).DistinctBy( p => p.Id ).OrderBy( p => p.Sort ).ToList() ) )
			.OrderBy( g => g.Run.First ).ThenBy( g => g.Programs[ 0 ].Sort )
			.ToList();

		return [ .. groups.Select( g =>
		{
			var who = groups.Count == 1 && g.Programs.Count == juniors && juniors > 1 ? "Junior"
				: g.Programs.Count == 1 ? g.Programs[ 0 ].Name
				: string.Join( " & ", g.Programs.Select( p => p.ShortName ?? p.MediumName ?? p.Name ) );

			return $"{who} {g.Run.Name} {when( g.Run )}";
		} ) ];
	}
}
