using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.History;
using Rtc.Web.Pages.Home;

namespace Rtc.Web.Pages.Admin.Seasons;

/// <summary>
/// A site's seasons with their weekly hours, and the exceptions to them. Seasons follow the request's context, so in Seasonal Maintenance
/// they're the draft's; exceptions, the preview and the bookings outside hours always read and write live.
/// </summary>
public sealed class IndexModel( RtcDbContext db, TimeProvider time ) : PageModel
{
	public const string Title = "Seasons & Hours";

	/// <summary>Handlers that change live rows while the page itself may be on the draft; the checklist doesn't count them.</summary>
	public static readonly IReadOnlySet<string> LiveHandlers = new HashSet<string>( StringComparer.OrdinalIgnoreCase ) { "DeleteScheduleException" };

	public const string PageName = "/Admin/Seasons/Index";

	/// <summary>History's query key splitting this page's history during Seasonal Maintenance: seasons from the draft, exceptions from live.</summary>
	public const string ShowKey = "show";
	public const string ShowSeasons = "seasons";
	public const string ShowExceptions = "schedule-exceptions";

	/// <returns>The section's history tables, narrowed by <paramref name="show"/> on this page; unchanged on any other.</returns>
	public static IReadOnlyList<string> HistoryTables( IReadOnlyList<string> tables, string page, string? show ) =>
		page != PageName ? tables
		: show == ShowExceptions ? [ nameof( SiteException ) ]
		: show == ShowSeasons ? [ .. tables.Where( t => t != nameof( SiteException ) ) ]
		: tables;

	/// <returns>True for this page's exception history, which reads live while the page itself reads the draft.</returns>
	public static bool IsExceptionHistory( HttpContext http, string page ) =>
		page == PageName
		&& http.GetEndpoint()?.Metadata.GetMetadata<HistoryOwner>() is not null
		&& string.Equals( http.Request.Query[ ShowKey ], ShowExceptions, StringComparison.Ordinal );

	/// <param name="Dates">"Sep 1, 2026 - May 31, 2027".</param>
	/// <param name="Status">"Current", "Ended" or null for one still to come.</param>
	/// <param name="Outside">Bookings outside its weekly hours, today on, apart from days an exception covers; 0 on a draft.</param>
	public sealed record SeasonRow( int Id, string Name, string Dates, IReadOnlyList<string> Hours, int BallMachines, string? Status, int Outside = 0, string Counts = "" );

	/// <param name="Hours">One line per weekly hours row: "Mon-Fri 6:00am-10:00pm".</param>
	/// <param name="Alert">When its Home page alert shows: "Showing now" or "From Dec 18".</param>
	/// <param name="Outside">Bookings left outside open hours on its days.</param>
	/// <param name="Members">Of those, member bookings (Reservations, Private Lessons): the ones charged if they stand.</param>
	/// <param name="Counts">"6 member bookings, 4 PCT bookings and 6 program bookings".</param>
	public sealed record ExceptionRow( int Id, string Name, string Dates, string Change, string? Reason, string Alert, int Outside, int Members = 0, string Counts = "" );

	public string SiteCode { get; private set; } = "";

	/// <summary>The page edits a Seasonal Maintenance draft: seasons save there, exceptions still save live.</summary>
	public bool IsDraft { get; private set; }

	public IReadOnlyList<SeasonRow> Seasons { get; private set; } = [];

	public IReadOnlyList<ExceptionRow> Exceptions { get; private set; } = [];

	public async Task OnGetAsync()
	{
		SiteCode = AdminSite.FromRoute( HttpContext )!;
		IsDraft = db.DraftSite is not null;
		var today = ClubTime.Today( time );

		var seasons = await db.SiteSeasons.AsNoTracking()
			.Where( s => s.Site.Code == SiteCode )
			.OrderByDescending( s => s.FirstDate )
			.ToListAsync();
		var ids = seasons.Select( s => s.Id ).ToList();
		var weekly = ( await db.SeasonHours.AsNoTracking().Where( h => ids.Contains( h.SeasonId ) ).ToListAsync() ).ToLookup( h => h.SeasonId );

		Seasons =
		[
			.. seasons.Select( s => new SeasonRow(
				s.Id,
				s.Name,
				$"{s.FirstDate:MMM d, yyyy} - {s.LastDate:MMM d, yyyy}",
				WeeklyHours.Lines( weekly[ s.Id ] ),
				s.BallMachineCount,
				s.LastDate < today ? "Ended" : s.FirstDate <= today ? "Current" : null
			) )
		];

		await using var opened = IsDraft ? db.OpenLive() : null;
		var live = opened ?? db;
		var site = await live.Sites.AsNoTracking().SingleAsync( s => s.Code == SiteCode );

		var exceptions = await live.SiteExceptions.AsNoTracking()
			.Where( e => e.SiteId == site.Id && !e.IsDeleted && e.LastDate >= today )
			.OrderBy( e => e.FirstDate ).ThenBy( e => e.Opens )
			.ToListAsync();

		if ( !IsDraft )
		{
			var rows = new List<SeasonRow>();

			foreach ( var ( row, season ) in Seasons.Zip( seasons ) )
			{
				var outsideSeason = await OutsideHours.ForSeasonAsync( db, season, exceptions, today );
				rows.Add( row with { Outside = outsideSeason.Count, Counts = OutsideHours.Counts( outsideSeason ) } );
			}

			Seasons = rows;
		}

		var outside = await OutsideHours.ForExceptionsAsync( live, site.Id, exceptions, today );

		Exceptions =
		[
			.. exceptions.Select( e => new ExceptionRow(
				e.Id,
				ScheduleExceptionModel.CrumbFor( e ),
				Dates( e.FirstDate, e.LastDate ),
				Describe( e ),
				e.Reason,
				Alert( e.FirstDate, today ),
				outside.Count( o => o.Date >= e.FirstDate && o.Date <= e.LastDate ),
				outside.Count( o => o.Date >= e.FirstDate && o.Date <= e.LastDate && o.Group == OutsideHours.Group.Members ),
				OutsideHours.Counts( outside.Where( o => o.Date >= e.FirstDate && o.Date <= e.LastDate ) )
			) )
		];
	}

	public async Task<IActionResult> OnPostDeleteScheduleExceptionAsync( int id )
	{
		var code = AdminSite.FromRoute( HttpContext );
		await using var opened = db.DraftSite is null ? null : db.OpenLive();
		var live = opened ?? db;
		var exception = await live.SiteExceptions.SingleOrDefaultAsync( e => e.Id == id && e.Site.Code == code && !e.IsDeleted );

		if ( exception is null ) return NotFound();

		var name = ScheduleExceptionModel.CrumbFor( exception );
		exception.IsDeleted = true;
		ContentHistoryWriter.AddChanges( live, exception, Title, name, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ), HistoryAction.Deleted );
		await live.SaveChangesAsync();

		TempData[ "Message" ] = $"Deleted the exception {name}. The site keeps its season's hours on those days. View History can restore it.";

		return Redirect( $"{Url.Page( "/Admin/Seasons/Index", new { site = code } )}#schedule-exceptions" );
	}

	/// <returns>"Closed all day", "Closed 1:00pm-5:00pm", "Special hours 8:00am-2:00pm", "Extra hours 4:00pm-8:00pm".</returns>
	public static string Describe( SiteException exception )
	{
		var times = exception.Opens is { } opens && exception.Closes is { } closes ? SiteHours.Format( [ new SiteHours.Range( opens, closes ) ] ) : null;

		return exception.Kind switch
		{
			SiteExceptionKind.Special => $"Special hours {times}".TrimEnd(),
			SiteExceptionKind.Extra => $"Extra hours {times}".TrimEnd(),
			_ => times is null ? "Closed all day" : $"Closed {times}"
		};
	}

	/// <returns>"Thu, Dec 25, 2026", "Dec 24 - Dec 26, 2026".</returns>
	public static string Dates( DateOnly first, DateOnly last ) => first == last
		? $"{first:ddd, MMM d, yyyy}"
		: first.Year == last.Year ? $"{first:MMM d} - {last:MMM d, yyyy}" : $"{first:MMM d, yyyy} - {last:MMM d, yyyy}";

	/// <returns>"Showing now", or "From Dec 18" when the Home page alert starts later.</returns>
	public static string Alert( DateOnly first, DateOnly today )
	{
		var from = first.AddDays( -ScheduleAlerts.LeadDays );
		return from <= today ? "Showing now" : $"From {from:MMM d}";
	}

	public static string DeleteWarning( ExceptionRow row ) => row.Outside == 0
		? $"The exception {row.Name} will be removed, with its Home page alert, and the site keeps its season's hours on those days. View History can restore it."
		: "Cancel them first (row menu, Cancel All Bookings) unless they really go ahead. View History can restore the exception.";

	/// <returns>The bold lead of the delete confirm while bookings in its closed time are uncancelled; null otherwise.</returns>
	public static string? DeleteStrong( ExceptionRow row ) => row.Outside == 0
		? null
		: $"Warning: {AffectedText( row.Outside )} in this exception's closed time {( row.Outside == 1 ? "isn't" : "aren't" )} cancelled ({row.Counts}). Deleting {row.Name} puts {( row.Outside == 1 ? "it" : "them" )} back on the schedule as if the site had never closed, and reports will count {( row.Outside == 1 ? "it" : "them" )} as played"
			+ ( row.Members == 0 ? "." : $": the {( row.Members == 1 ? "member booking would be charged" : $"{row.Members} member bookings would be charged" )}." );

	public static string CancelAllWarning( ExceptionRow row ) =>
		$"Cancel all {AffectedText( row.Outside )} in {row.Name}: {row.Counts}? Each date is cancelled on its own; a series keeps its other dates. Tell the people first: the exception's page lists who.";

	public static string CancelAllWarning( SeasonRow row ) =>
		$"Cancel all {AffectedText( row.Outside )} outside {row.Name}'s weekly hours: {row.Counts}? Each date is cancelled on its own; a series keeps its other dates. Tell the people first: the season's page lists who.";

	/// <returns>"1 affected booking", "16 affected bookings".</returns>
	public static string AffectedText( int count ) => count == 1 ? "1 affected booking" : $"{count} affected bookings";
}
