using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Events;
using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.Home;

/// <summary>This Week at RTC: the current season site's seven days from today, from its closures, events, session starts and class times inside running sessions (RTC-07).</summary>
public static class ThisWeek
{
	public enum ItemKind { Plain, Closure, Event }

	/// <param name="Detail">Times or a short note; null with none.</param>
	/// <param name="Theme">An event's theme, for its icon.</param>
	/// <param name="Path">An event's page.</param>
	/// <param name="Times">A program's class times that day, for Today's card and the start times in a day's column; empty with none.</param>
	/// <param name="Note">What <paramref name="Detail"/> says besides <paramref name="Times"/>, e.g. "Session 3 begins"; null with nothing.</param>
	public sealed record Item( string Title, string? Detail, ItemKind Kind = ItemKind.Plain, EventTheme Theme = EventTheme.None, string? Path = null, IReadOnlyList<TimeRange>? Times = null, string? Note = null )
	{
		public IReadOnlyList<TimeRange> Times { get; init; } = Times ?? [];
	}

	/// <summary>One class time on Today's card.</summary>
	public enum Progress { Done, Now, Later }

	public sealed record Day( DateOnly Date, bool IsToday, IReadOnlyList<Item> Items );

	/// <summary>An event on today or tomorrow, shown large under the week.</summary>
	/// <param name="Heading">"Today", "We're Having a Blast!" or "Tomorrow".</param>
	/// <param name="AddPhotos">Today's occurrence, which staff can add photos to; null for Tomorrow.</param>
	/// <param name="Shot">Today's first gallery photo, opening the photo viewer in place of the tile's photo; null with none or for Tomorrow.</param>
	public sealed record Spotlight( string Heading, EventTile Tile, AddPhotosButton? AddPhotos = null, PhotoViewer.Shot? Shot = null, PhotoViewer.Gallery? Gallery = null );

	/// <summary>An event that ended in the last week with photos or a Closing Summary, under We Had a Blast!</summary>
	/// <param name="Shot">The gallery's first photo, opening the photo viewer; null with no photos.</param>
	/// <param name="Thumbnail">The Thumbnail, shown when the gallery is empty; null otherwise.</param>
	/// <param name="SummaryHtml">The rendered Closing Summary; empty with none.</param>
	public sealed record Recap( string Path, string Title, string Days, EventTheme Theme, PhotoViewer.Shot? Shot, PhotoViewer.Photo? Thumbnail, int PhotoCount, string SummaryHtml, PhotoViewer.Gallery Gallery );

	/// <param name="Dates">"November 23-29", "November 30 - December 6".</param>
	/// <param name="Now">The club's time of day, splitting Today's class times into earlier, on court now and later.</param>
	public sealed record View( string Dates, string SiteName, IReadOnlyList<Day> Days, IReadOnlyList<Spotlight> Spotlights, IReadOnlyList<Recap> Recaps, TimeOnly Now = default )
	{
		public Progress ProgressOf( TimeRange time ) => time.End <= Now ? Progress.Done : time.Start <= Now ? Progress.Now : Progress.Later;

		public bool HasDays => Days.Any( d => d.Items.Count > 0 );

		public bool IsEmpty => !HasDays && Spotlights.Count == 0 && Recaps.Count == 0;

		/// <summary>Today's and the recaps' galleries for the page's photo viewer.</summary>
		public IEnumerable<PhotoViewer.Gallery> Galleries =>
			Spotlights.Where( s => s.Shot is not null ).Select( s => s.Gallery! )
				.Concat( Recaps.Where( r => r.Shot is not null ).Select( r => r.Gallery ) );
	}

	/// <param name="hours">Covering today to thirteen days ahead.</param>
	/// <param name="dates">Every event date, from <see cref="EventList.LoadAsync"/>.</param>
	/// <param name="next">Shows the seven days after these; Today, Tomorrow and We Had a Blast! stay about today.</param>
	public static async Task<View> LoadAsync( RtcDbContext db, Site site, SiteHours hours, IReadOnlyList<SiteProgram> programs, IReadOnlyList<EventList.Dated> dates, DateTime now, bool next = false )
	{
		var today = DateOnly.FromDateTime( now );
		var first = today.AddDays( next ? 7 : 0 );
		var last = first.AddDays( 6 );
		var tomorrow = today.AddDays( 1 );

		var exceptions = await db.SiteExceptions.AsNoTracking()
			.Where( e => e.SiteId == site.Id && e.FirstDate <= last && e.LastDate >= first )
			.OrderBy( e => e.FirstDate )
			.ToListAsync();

		var atSite = dates.Where( d => d.Event.SiteId == null || d.Event.SiteId == site.Id ).ToList();
		var events = atSite.Where( d => d.First <= last && d.Last >= first ).ToList();

		var ofSite = programs.Where( p => p.SiteId == site.Id ).ToList();
		var days = new List<Day>();

		for ( var date = first; date <= last; date = date.AddDays( 1 ) )
		{
			var open = hours.For( site.Id, date );
			var items = new List<Item>();

			items.AddRange( exceptions.Where( e => e.FirstDate <= date && e.LastDate >= date ).Select( Closure ) );
			items.AddRange( events.Where( d => d.First <= date && d.Last >= date ).Select( EventItem ) );
			items.AddRange( ofSite
				.SelectMany( p => ProgramItems( p, date, open ) )
				.OrderBy( p => p.Starts )
				.Select( p => p.Item ) );

			days.Add( new Day( date, date == today, items ) );
		}

		var spotlights = atSite.Where( d => d.First == tomorrow ).Select( d => TomorrowOf( d, today ) )
			.Concat( atSite.Where( d => d.Status == EventList.Status.Now ).Select( d => TodayOf( d, today ) ) )
			.ToList();

		var recaps = atSite
			.Where( d => d.IsPast && d.Last >= today.AddDays( -7 ) && ( d.Photos.Count > 0 || d.SummaryHtml != "" ) )
			.OrderByDescending( d => d.Last )
			.Select( RecapOf )
			.ToList();

		return new View( Dates( first, last ), site.Name, days, spotlights, recaps, TimeOnly.FromDateTime( now ) );
	}

	public static Spotlight TomorrowOf( EventList.Dated date, DateOnly today ) => new( "Tomorrow", EventTile.For( date, today ) );

	public static Spotlight TodayOf( EventList.Dated date, DateOnly today )
	{
		var addPhotos = date.Occurrence.Id == 0 ? null : new AddPhotosButton( date.Occurrence.EventId, date.Occurrence.Id );
		return date.Photos.Count == 0
			? new Spotlight( "Today", EventTile.For( date, today ), addPhotos )
			: new Spotlight( "We're Having a Blast!", EventTile.For( date, today ), addPhotos,
				new PhotoViewer.Shot( date.GalleryKey, 0, date.Photos.Count, date.Photos[ 0 ] ), date.Gallery );
	}

	public static Recap RecapOf( EventList.Dated date ) => new(
		date.Path, date.Title, EventWhen.Days( date.First, date.Last ), date.Event.Theme,
		date.Photos.Count == 0 ? null : new PhotoViewer.Shot( date.GalleryKey, 0, date.Photos.Count, date.Photos[ 0 ] ),
		date.Photos.Count == 0 && date.Occurrence.Image is not null ? date.Lead : null,
		date.Photos.Count, date.SummaryHtml, date.Gallery );

	public static DateOnly Monday( DateOnly date ) => date.AddDays( -( ( (int)date.DayOfWeek + 6 ) % 7 ) );

	/// <returns>The event's title, with its Who and times, e.g. "Adults · 6:00-9:00pm".</returns>
	public static Item EventItem( EventList.Dated date )
	{
		var detail = string.Join( " · ", new[] { date.Who, Admin.Events.EventDates.Times( date.Occurrence.StartTime, date.Occurrence.EndTime ) }.Where( part => !string.IsNullOrEmpty( part ) ) );

		return new Item( date.Title, detail == "" ? null : detail, ItemKind.Event, date.Event.Theme, date.Path );
	}

	private static Item Closure( SiteException exception )
	{
		var times = exception.Opens is { } opens && exception.Closes is { } closes ? Span( opens, closes ) : null;

		var title = exception.Kind switch
		{
			SiteExceptionKind.Special => "Special Hours",
			SiteExceptionKind.Extra => "Extra Hours",
			_ => times is null ? "Closed" : $"Closed {times}"
		};

		var detail = exception.Kind == SiteExceptionKind.Closed ? exception.Reason
			: string.Join( " · ", new[] { times, exception.Reason }.Where( part => !string.IsNullOrEmpty( part ) ) );

		return new Item( title, string.IsNullOrEmpty( detail ) ? null : detail, exception.Kind == SiteExceptionKind.Closed ? ItemKind.Closure : ItemKind.Plain );
	}

	/// <returns>The program's line for the day (a session starting, its class times, or both) and one line per special day titled by its label. <c>Starts</c> orders the day's lines.</returns>
	public static List<(Item Item, int Starts)> ProgramItems( SiteProgram program, DateOnly date, SiteHours.Day open )
	{
		var lines = new List<(Item Item, int Starts)>();
		if ( ProgramItem( program, date, open ) is { } line ) lines.Add( line );

		if ( !open.IsOpen ) return lines;

		var specials = program.Schedules
			.Where( s => s.Sessions.Count == 0 ? open.InSeason : s.Sessions.Any( session => Runs( session, date ) ) )
			.SelectMany( s => HoursRow.Held( s.Hours, s.Sessions.FirstOrDefault( session => Runs( session, date ) ) )
				.Where( h => h.Label is not null && h.Days.Contains( date.DayOfWeek ) ) )
			.GroupBy( h => h.Label!, StringComparer.OrdinalIgnoreCase );

		foreach ( var special in specials )
		{
			var times = Merge( special.SelectMany( h => h.Cells.SelectMany( c => c.Times ) ) );
			if ( times.Count == 0 ) continue;

			lines.Add( ( new Item( special.Key, string.Join( " · ", times.Select( t => Span( t.Start, t.End ) ) ), Times: times ), times[ 0 ].Start.Hour * 60 + times[ 0 ].Start.Minute ) );
		}

		return lines;
	}

	private static (Item Item, int Starts)? ProgramItem( SiteProgram program, DateOnly date, SiteHours.Day open )
	{
		var starting = program.Schedules
			.SelectMany( s => s.Sessions )
			.Where( s => s.Ranges.Count > 0 && s.Ranges.Min( r => r.First ) == date )
			.Select( s => s.Name )
			.Distinct()
			.ToList();

		var times = open.IsOpen
			? Merge( program.Schedules
				.Where( s => s.Sessions.Count == 0 ? open.InSeason : s.Sessions.Any( session => Runs( session, date ) ) )
				.SelectMany( s => HoursRow.Held( s.Hours, s.Sessions.FirstOrDefault( session => Runs( session, date ) ) )
					.Where( h => h.Label is null && h.Days.Contains( date.DayOfWeek ) ) )
				.SelectMany( h => h.Cells.SelectMany( c => c.Times ) ) )
			: [];

		if ( starting.Count == 0 && times.Count == 0 ) return null;

		var parts = starting.Select( name => $"{name} begins" ).Concat( times.Select( t => Span( t.Start, t.End ) ) );
		var starts = times.Count == 0 ? -1 : times[ 0 ].Start.Hour * 60 + times[ 0 ].Start.Minute;

		var note = starting.Count == 0 ? null : string.Join( " · ", starting.Select( name => $"{name} begins" ) );

		return ( new Item( program.MediumName ?? program.Name, string.Join( " · ", parts ), Times: times, Note: note ), starts );
	}

	private static bool Runs( ProgramSession session, DateOnly date ) =>
		session.Ranges.Any( r => r.First <= date && r.Last >= date ) && !session.Skips.Any( r => r.First <= date && r.Last >= date );

	private static List<TimeRange> Merge( IEnumerable<TimeRange> times )
	{
		var merged = new List<TimeRange>();

		foreach ( var time in times.OrderBy( t => t.Start ) )
		{
			if ( merged.Count > 0 && time.Start <= merged[ ^1 ].End )
			{
				merged[ ^1 ] = merged[ ^1 ] with { End = time.End > merged[ ^1 ].End ? time.End : merged[ ^1 ].End };
			}
			else
			{
				merged.Add( time );
			}
		}

		return merged;
	}

	/// <returns>"9a", "10:30a", "4p": a start time in a day's column.</returns>
	public static string Short( TimeOnly time ) =>
		$"{( time.Hour % 12 == 0 ? 12 : time.Hour % 12 )}{( time.Minute == 0 ? "" : $":{time.Minute:00}" )}{( time.Hour < 12 ? "a" : "p" )}";

	/// <returns>"9:00-11:00am", "11:30am-1:00pm".</returns>
	public static string Span( TimeOnly start, TimeOnly end )
	{
		var first = SiteHours.Clock( start );
		var last = SiteHours.Clock( end );

		return first[ ^2.. ] == last[ ^2.. ] ? $"{first[ ..^2 ]}-{last}" : $"{first}-{last}";
	}

	private static string Dates( DateOnly monday, DateOnly sunday ) => monday.Month == sunday.Month
		? $"{monday.ToString( "MMMM d", CultureInfo.InvariantCulture )}-{sunday.Day}"
		: $"{monday.ToString( "MMMM d", CultureInfo.InvariantCulture )} - {sunday.ToString( "MMMM d", CultureInfo.InvariantCulture )}";
}
