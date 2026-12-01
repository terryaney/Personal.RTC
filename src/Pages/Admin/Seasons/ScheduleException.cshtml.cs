using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Admin.History;

namespace Rtc.Web.Pages.Admin.Seasons;

/// <summary>One exception to a season's hours; always saved to live, even while the site has a draft (<see cref="SiteSections.LivePages"/>).</summary>
public sealed class ScheduleExceptionModel( RtcDbContext db, TimeProvider time ) : PageModel
{
	public const string PageName = "/Admin/Seasons/ScheduleException";
	public const string AddHeading = "Add Schedule Exception";
	public const string EditHeading = "Edit Schedule Exception";

	/// <summary>An exception can't run longer than this.</summary>
	public const int MaxDays = 366;

	/// <summary>The kinds staff pick from Seasons &amp; Hours' Add menu; an exception keeps its kind.</summary>
	public static readonly IReadOnlyList<(SiteExceptionKind Kind, string Label, string Note)> Kinds =
	[
		( SiteExceptionKind.Closed, "Closed", "All day, or from one time until another" ),
		( SiteExceptionKind.Special, "Special Hours", "These hours replace the day's" ),
		( SiteExceptionKind.Extra, "Extra Hours", "Open longer, or on a day that's closed" )
	];

	[EditsTable( nameof( SiteException ) )]
	public sealed class ExceptionInput
	{
		public const string LastDateRule = "Enter a date on or after First Day, within a year of it, or leave it blank for one day.";
		public const string OpensRule = "Enter a time, or leave From and Until blank to close all day.";
		public const string ClosesRule = "Enter a time after From.";

		[Display( Name = "Exception" )]
		public SiteExceptionKind Kind { get; set; } = SiteExceptionKind.Closed;

		[Required, Rule( "Enter a date." ), Display( Name = "First Day" )]
		public DateOnly? FirstDate { get; set; }

		[Rule( LastDateRule ), Display( Name = "Last Day" )]
		public DateOnly? LastDate { get; set; }

		[Rule( OpensRule ), Display( Name = "From" )]
		public TimeOnly? Opens { get; set; }

		[Rule( ClosesRule ), Display( Name = "Until" )]
		public TimeOnly? Closes { get; set; }

		[Required, StringLength( 100 ), Rule( "Enter 1 to 100 characters." )]
		public string Reason { get; set; } = "";
	}

	[BindProperty( SupportsGet = true )]
	public int? Id { get; set; }

	/// <summary>The Add menu's choice for a new exception; ignored when editing.</summary>
	[BindProperty( Name = "kind", SupportsGet = true )]
	public SiteExceptionKind? NewKind { get; set; }

	[BindProperty]
	public ExceptionInput Input { get; set; } = new();

	public string SiteCode { get; private set; } = "";

	/// <summary>The site is in Seasonal Maintenance Mode, so the intro says this saves live anyway.</summary>
	public bool InMaintenance { get; private set; }

	/// <summary>Bookings left outside open hours on the saved row's days, today on.</summary>
	public IReadOnlyList<OutsideHours.Row> Outside { get; private set; } = [];

	/// <summary>The page reopened after a save left new bookings outside open hours.</summary>
	public bool JustSaved { get; private set; }

	public const string SavedOutsideKey = "ExceptionSavedOutside";

	public string Heading => Id is null ? AddHeading : EditHeading;

	public string CrumbTitle { get; private set; } = AddHeading;

	public string KindLabel => Kinds.Single( k => k.Kind == Input.Kind ).Label;

	public async Task<IActionResult> OnGetAsync()
	{
		var exception = await LoadAsync();
		if ( Id is not null && exception is null ) return NotFound();

		JustSaved = TempData[ SavedOutsideKey ] is true && Outside.Count > 0;

		if ( exception is null )
		{
			Input.FirstDate = ClubTime.Today( time );
			return Page();
		}

		Input = new ExceptionInput
		{
			Kind = exception.Kind,
			FirstDate = exception.FirstDate,
			LastDate = exception.LastDate == exception.FirstDate ? null : exception.LastDate,
			Opens = exception.Opens,
			Closes = exception.Closes,
			Reason = exception.Reason ?? ""
		};

		return Page();
	}

	public async Task<IActionResult> OnPostAsync()
	{
		var exception = await LoadAsync();
		if ( Id is not null && exception is null ) return NotFound();

		var site = await db.Sites.AsNoTracking().SingleAsync( s => s.Code == SiteCode );
		const string input = nameof( Input );
		var whole = Input.Opens is null && Input.Closes is null;

		if ( Input.FirstDate is { } first && Input.LastDate is { } last && ( last < first || last.DayNumber - first.DayNumber >= MaxDays ) )
		{
			ModelState.AddModelError( $"{input}.{nameof( Input.LastDate )}", ExceptionInput.LastDateRule );
		}

		if ( !whole || Input.Kind != SiteExceptionKind.Closed )
		{
			if ( Input.Opens is null ) ModelState.AddModelError( $"{input}.{nameof( Input.Opens )}", Input.Kind == SiteExceptionKind.Closed ? ExceptionInput.OpensRule : "Enter a time." );
			if ( Input.Closes is null || Input.Opens is { } opens && Input.Closes <= opens ) ModelState.AddModelError( $"{input}.{nameof( Input.Closes )}", ExceptionInput.ClosesRule );
		}

		if ( !ModelState.IsValid ) return Page();

		var adding = exception is null;

		if ( exception is null )
		{
			exception = new SiteException { SiteId = site.Id, Kind = Input.Kind };
			db.SiteExceptions.Add( exception );
		}

		exception.FirstDate = Input.FirstDate!.Value;
		exception.LastDate = Input.LastDate ?? exception.FirstDate;
		exception.Opens = whole && Input.Kind == SiteExceptionKind.Closed ? null : Input.Opens;
		exception.Closes = whole && Input.Kind == SiteExceptionKind.Closed ? null : Input.Closes;
		exception.Reason = Input.Reason.Trim();

		var name = CrumbFor( exception );
		var changedBy = User.FindFirstValue( ClaimTypes.Email )!;
		var now = ClubTime.Now( time );

		if ( adding )
		{
			await db.SaveChangesAsync();
			ContentHistoryWriter.AddCreated( db, exception, IndexModel.Title, name, changedBy, now );
		}
		else if ( !ContentHistoryWriter.AddChanges( db, exception, IndexModel.Title, name, changedBy, now ) )
		{
			TempData[ "Message" ] = ContentHistoryWriter.NothingChanged;
			return RedirectToPage( "/Admin/Seasons/Index", new { site = SiteCode } );
		}

		await db.SaveChangesAsync();

		var before = Outside.Select( o => o.BookingId ).ToHashSet();
		var outside = await ListOutsideAsync( exception );

		if ( outside.Count > 0 && !before.SetEquals( outside.Select( o => o.BookingId ) ) )
		{
			TempData[ SavedOutsideKey ] = true;
			return Redirect( $"{Url.Page( PageName, new { site = SiteCode, id = exception.Id } )}#outside-hours" );
		}

		TempData[ "Message" ] = adding ? $"Added the exception {name}." : $"Saved the exception {name}.";

		return RedirectToPage( "/Admin/Seasons/Index", new { site = SiteCode } );
	}

	/// <summary>Cancels one booking left in closed time, as the Full Schedule's trash can would; a series keeps its other dates.</summary>
	public async Task<IActionResult> OnPostCancelAsync( int bookingId )
	{
		if ( !User.MakesBookings() ) return Forbid();
		if ( await LoadAsync() is null ) return NotFound();

		var deleted = await CancelAsync( bookingId );
		if ( deleted.Problem is not null ) TempData[ "Error" ] = deleted.Problem;
		else TempData[ "Message" ] = deleted.Message;

		return Redirect( $"{Url.Page( PageName, new { site = SiteCode, id = Id } )}#outside-hours" );
	}

	/// <summary>Cancels every booking left in the exception's closed time, today on, or only one group's.</summary>
	/// <param name="back">"list" returns to Seasons &amp; Hours (its row menu); otherwise to this page.</param>
	/// <param name="group">An <see cref="OutsideHours.Groups"/> key ("members", "pct", "programs"); null for every booking.</param>
	public async Task<IActionResult> OnPostCancelAllAsync( string? back, string? group )
	{
		if ( !User.MakesBookings() ) return Forbid();
		if ( await LoadAsync() is not { } exception ) return NotFound();

		var site = await db.Sites.AsNoTracking().SingleAsync( s => s.Code == SiteCode );
		var ( message, problem ) = await OutsideHours.CancelAsync( db, site, OutsideHours.InGroup( Outside, group ), User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ), User.IsInRole( nameof( StaffRole.Admin ) ), CrumbFor( exception ) );
		TempData[ "Message" ] = message;
		if ( problem is not null ) TempData[ "Error" ] = problem;

		return back == "list"
			? RedirectToPage( "/Admin/Seasons/Index", new { site = SiteCode } )
			: Redirect( $"{Url.Page( PageName, new { site = SiteCode, id = Id } )}#outside-hours" );
	}

	private async Task<Courts.BookingSave.Deleted> CancelAsync( int bookingId )
	{
		var site = await db.Sites.AsNoTracking().SingleAsync( s => s.Code == SiteCode );
		return await Courts.BookingSave.DeleteAsync( db, site, bookingId, Courts.BookingRepeat.Scope.One, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ), User.IsInRole( nameof( StaffRole.Admin ) ) );
	}

	/// <returns>Bookings left outside open hours on the exception's days, from today on.</returns>
	private Task<IReadOnlyList<OutsideHours.Row>> ListOutsideAsync( SiteException exception )
	{
		var today = ClubTime.Today( time );
		var first = exception.FirstDate > today ? exception.FirstDate : today;

		return exception.LastDate < first ? Task.FromResult<IReadOnlyList<OutsideHours.Row>>( [] ) : OutsideHours.ListAsync( db, exception.SiteId, first, exception.LastDate );
	}

	/// <returns>"Closed Dec 25, 2026", "Special Hours Dec 24, 2026", "Extra Hours May 8 - May 10, 2027": the row's name in History and the crumbs.</returns>
	public static string CrumbFor( SiteException exception )
	{
		var kind = Kinds.Single( k => k.Kind == exception.Kind ).Label;

		return exception.FirstDate == exception.LastDate
			? $"{kind} {exception.FirstDate:MMM d, yyyy}"
			: $"{kind} {exception.FirstDate:MMM d} - {exception.LastDate:MMM d, yyyy}";
	}

	/// <summary>Sets <see cref="ExceptionInput.Kind"/> from the saved row, else the Add menu's choice, so a posted value never changes it.</summary>
	private async Task<SiteException?> LoadAsync()
	{
		SiteCode = AdminSite.FromRoute( HttpContext )!;
		InMaintenance = await db.Sites.AnyAsync( s => s.Code == SiteCode && s.MaintenanceStartedAt != null );
		Input.Kind = NewKind is { } kind && Enum.IsDefined( kind ) ? kind : SiteExceptionKind.Closed;

		if ( Id is null ) return null;

		var exception = await db.SiteExceptions.SingleOrDefaultAsync( e => e.Id == Id && e.Site.Code == SiteCode && !e.IsDeleted );
		if ( exception is null ) return null;

		Input.Kind = exception.Kind;
		CrumbTitle = CrumbFor( exception );
		Outside = await ListOutsideAsync( exception );

		return exception;
	}
}
