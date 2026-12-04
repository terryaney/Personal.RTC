using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Home;
using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.Courts;

public sealed class CourtsModel( RtcDbContext db, TimeProvider time, IEmailSender email ) : PageModel
{
	public const string ScheduleView = "schedule";

	/// <summary>What the page's 2-minute timer redraws: the 60/90-Min lines, and Open Times (or why there are none) or the Full Schedule.</summary>
	public sealed record Refresh( Availability.Lines Lines, OpenTimes.View? Open, string? Closed, CourtSchedule.View? Schedule, IReadOnlyList<PaymentNeeded.Item> Payments );

	/// <param name="PaidBy">"Cash" or "Credit".</param>
	public sealed record PaidInput( int? PlayerId, string? PaidBy, int? MachineBookingId = null );

	/// <summary>Signed in with the Bookings policy: every name, the Full Schedule switch, quick-book and any date (RTC-04).</summary>
	public bool Staff { get; private set; }

	/// <summary>Both sites, Indoor first, with their active court counts, for the site tabs.</summary>
	public IReadOnlyList<(PublicLayout.SiteInfo Site, int Courts)> Tabs { get; private set; } = [];

	public PublicLayout.SiteInfo Site { get; private set; } = null!;

	public int Courts { get; private set; }

	public int BookingWindowDays { get; private set; }

	public DateOnly Date { get; private set; }

	public bool IsToday { get; private set; }

	/// <summary>Staff on today or a later day: quick-book, Book Other Time and the Full Schedule's open slots open the booking dialog.</summary>
	public bool CanBook { get; private set; }

	/// <summary>"schedule" while the Full Schedule shows; null for Open Times.</summary>
	public string? View { get; private set; }

	public WeekStrip.View Week { get; private set; } = null!;

	public Availability.Lines Lines { get; private set; } = null!;

	/// <summary>Null when the site is closed that day or for the rest of it; <see cref="Closed"/> says which.</summary>
	public OpenTimes.View? Open { get; private set; }

	/// <summary>"Closed for the rest of the day", "Closed for the season · reopens May 16"; null while open.</summary>
	public string? Closed { get; private set; }

	/// <summary>The Full Schedule, at <c>/courts/{site}/schedule</c>: every name for staff; the public's render is reachable only by that address until Terry decides (RTC-04).</summary>
	public CourtSchedule.View? Schedule { get; private set; }

	/// <summary>Staff only: the day's players not yet paid, for the Payment Needed callout; empty for the public.</summary>
	public IReadOnlyList<PaymentNeeded.Item> Payments { get; private set; } = [];

	/// <summary>Book Again (<c>?again=</c>, from a schedule exception's Reschedule): the booking a new one replaces; null otherwise.</summary>
	public int? AgainId { get; private set; }

	/// <summary>"Reservation, Court 6, 9:30am-11am, Thursday, December 3": the booking being booked again.</summary>
	public string? AgainSay { get; private set; }

	/// <summary>Book Again's way back (<c>?back=</c>): the admin page Reschedule came from, returned to after the save; null otherwise.</summary>
	public string? BackUrl { get; private set; }

	/// <summary>Staff on today, with open time left: the staff bar offers Close Now.</summary>
	public bool CanCloseNow { get; private set; }

	/// <summary>Staff on today, after Close Now: the staff bar offers Reopen.</summary>
	public bool CanReopen { get; private set; }

	/// <returns>This page for the same site and day, with <paramref name="view"/>; app-relative.</returns>
	public string PathFor( string siteCode, string? view ) => WeekStrip.Path( siteCode, Date, ClubTime.Today( time ), view );

	/// <returns>The Full Schedule button's tooltip while players are unpaid.</returns>
	public static string PaymentsTip( int unpaid ) => unpaid == 1
		? "There's 1 payment to collect. Open the Full Schedule for the Payment Needed list."
		: $"There are {unpaid} payments to collect. Open the Full Schedule for the Payment Needed list.";

	/// <returns>This page for today, in the same site and view; app-relative.</returns>
	public string TodayPath( string siteCode ) => WeekStrip.Path( siteCode, ClubTime.Today( time ), ClubTime.Today( time ), View );

	public async Task<IActionResult> OnGetAsync( string site, string? date, string? view )
	{
		if ( !await LoadAsync( site, date, view ) ) return NotFound();

		return Page();
	}

	public async Task<IActionResult> OnGetRefreshAsync( string site, string? date, string? view )
	{
		if ( !await LoadAsync( site, date, view ) ) return NotFound();

		return new JsonResult( new Refresh( Lines, Open, Closed, Schedule, Payments ) );
	}

	/// <summary>The booking dialog's day: open and booked half hours, rates, ball machines and the busiest members; with <paramref name="booking"/>, that booking for Edit Booking, or read-only.</summary>
	/// <param name="again">Book Again: the booking whose values fill New Booking.</param>
	public async Task<IActionResult> OnGetDialogAsync( string site, string? date, int? booking, int? again )
	{
		if ( !User.MakesBookings() ) return StatusCode( StatusCodes.Status403Forbidden );
		if ( await SiteAsync( site ) is not { } row ) return NotFound();

		var now = ClubTime.Now( time );

		if ( booking is { } id )
		{
			return await BookingDialog.LoadBookingAsync( db, row, id, now, BooksAnyStart ) is { } view ? new JsonResult( view ) : NotFound();
		}

		var chosen = DateOnly.TryParseExact( date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed ) ? parsed : DateOnly.FromDateTime( now );

		if ( again is { } original )
		{
			return await BookingDialog.LoadAgainAsync( db, row, chosen, original, now, BooksAnyStart ) is { } view ? new JsonResult( view ) : NotFound();
		}

		return new JsonResult( await BookingDialog.LoadAsync( db, row, chosen, now, BooksAnyStart ) );
	}

	/// <summary>The Players picker's search, busiest first.</summary>
	public async Task<IActionResult> OnGetMembersAsync( string site, string? q )
	{
		if ( !User.MakesBookings() ) return StatusCode( StatusCodes.Status403Forbidden );
		if ( await SiteAsync( site ) is not { } row ) return NotFound();

		return new JsonResult( await BookingMembers.SearchAsync( db, q, ClubTime.Today( time ), row.Id ) );
	}

	public async Task<IActionResult> OnPostSaveAsync( string site, [FromBody] BookingSave.Input? input )
	{
		if ( !User.MakesBookings() ) return StatusCode( StatusCodes.Status403Forbidden );
		if ( input is null ) return BadRequest();
		if ( await SiteAsync( site ) is not { } row ) return NotFound();

		var staff = User.FindFirstValue( ClaimTypes.Email )!;
		var result = await BookingSave.SaveAsync( db, email, row, input, staff, ClubTime.Now( time ), BooksAnyStart );

		if ( result.Saved is { } saved && input.BookingId is null && input.Replaces is { } original )
		{
			var cancelled = await BookingSave.DeleteAsync( db, row, original, BookingRepeat.Scope.One, staff, ClubTime.Now( time ), BooksAnyStart );
			var line = cancelled.Problem ?? cancelled.Message ?? "";
			result = result with { Saved = saved with { Facts = [ .. saved.Facts, new BookingSave.Fact( "Original", [ line ] ) ] } };
		}

		return new JsonResult( result );
	}

	public async Task<IActionResult> OnPostAttendanceAsync( string site, [FromBody] BookingSave.AttendanceInput? input )
	{
		if ( !User.MakesBookings() ) return StatusCode( StatusCodes.Status403Forbidden );
		if ( input?.Players is null ) return BadRequest();
		if ( await SiteAsync( site ) is not { } row ) return NotFound();
		return new JsonResult( await BookingSave.AppendAttendanceAsync( db, row, input, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ) ) );
	}

	/// <summary>A drop on the staff Full Schedule, and its Undo.</summary>
	public async Task<IActionResult> OnPostMoveAsync( string site, [FromBody] BookingMove.Input? input )
	{
		if ( !User.MakesBookings() ) return StatusCode( StatusCodes.Status403Forbidden );
		if ( input is null ) return BadRequest();
		if ( await SiteAsync( site ) is not { } row ) return NotFound();

		return new JsonResult( await BookingMove.MoveAsync( db, email, row, input, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ), BooksAnyStart ) );
	}

	/// <summary>Edit Booking's trash can and the Full Schedule's quick delete: cancels the booking.</summary>
	public async Task<IActionResult> OnPostDeleteAsync( string site, [FromBody] BookingSave.DeleteInput? input )
	{
		if ( !User.MakesBookings() ) return StatusCode( StatusCodes.Status403Forbidden );
		if ( input is null ) return BadRequest();
		if ( await SiteAsync( site ) is not { } row ) return NotFound();

		return new JsonResult( await BookingSave.DeleteAsync( db, row, input.BookingId, BookingRepeat.ParseScope( input.Scope ), User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ), BooksAnyStart ) );
	}

	/// <summary>Payment Needed's Cash or Credit: sets one player's Paid in place.</summary>
	public async Task<IActionResult> OnPostPaidAsync( string site, [FromBody] PaidInput? input )
	{
		if ( !User.MakesBookings() ) return StatusCode( StatusCodes.Status403Forbidden );
		if ( input is null || ( input.PlayerId is null ) == ( input.MachineBookingId is null ) || !Enum.TryParse<PaymentMethod>( input.PaidBy, out var paidBy ) || !Enum.IsDefined( paidBy ) ) return BadRequest();

		var staff = User.FindFirstValue( ClaimTypes.Email )!;
		var now = ClubTime.Now( time );
		var set = input.MachineBookingId is { } bookingId
			? await PaymentNeeded.SetMachineAsync( db, site.ToLowerInvariant(), bookingId, paidBy, staff, now )
			: await PaymentNeeded.SetAsync( db, site.ToLowerInvariant(), input.PlayerId!.Value, paidBy, staff, now );

		return set ? new NoContentResult() : NotFound();
	}

	/// <summary>Close Now's dialog: the time it closes and the bookings in it.</summary>
	public async Task<IActionResult> OnGetCloseNowAsync( string site )
	{
		if ( !User.MakesBookings() ) return StatusCode( StatusCodes.Status403Forbidden );
		if ( await SiteAsync( site ) is not { } row ) return NotFound();

		return new JsonResult( await CloseNow.PlanAsync( db, row, ClubTime.Now( time ) ) );
	}

	/// <returns>204 once closed; 400 with the problem as text.</returns>
	public async Task<IActionResult> OnPostCloseNowAsync( string site, [FromBody] CloseNow.Input? input )
	{
		if ( !User.MakesBookings() ) return StatusCode( StatusCodes.Status403Forbidden );
		if ( input is null ) return BadRequest();
		if ( await SiteAsync( site ) is not { } row ) return NotFound();

		var problem = await CloseNow.CloseAsync( db, row, input, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ) );

		return problem is null ? new NoContentResult() : BadRequest( problem );
	}

	public async Task<IActionResult> OnPostReopenAsync( string site )
	{
		if ( !User.MakesBookings() ) return StatusCode( StatusCodes.Status403Forbidden );
		if ( await SiteAsync( site ) is not { } row ) return NotFound();

		return await CloseNow.ReopenAsync( db, row, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ) ) ? new NoContentResult() : NotFound();
	}

	/// <summary>Only Admin books a start already past today, until Terry decides whether another role should (RTC-04, RTC-11).</summary>
	private bool BooksAnyStart => User.IsInRole( nameof( StaffRole.Admin ) );

	private Task<Site?> SiteAsync( string site ) => db.Sites.AsNoTracking().SingleOrDefaultAsync( s => s.Code == site.ToLowerInvariant() );

	/// <returns>False for an unknown site.</returns>
	private async Task<bool> LoadAsync( string site, string? date, string? view )
	{
		var now = ClubTime.Now( time );
		var today = DateOnly.FromDateTime( now );
		var sites = await db.Sites.AsNoTracking().OrderBy( s => s.Id ).ToListAsync();

		var row = sites.SingleOrDefault( s => s.Code == site.ToLowerInvariant() );
		if ( row is null ) return false;

		Staff = User.MakesBookings();

		var counts = await db.Courts.AsNoTracking().Where( c => c.Active ).GroupBy( c => c.SiteId ).Select( g => new { g.Key, Count = g.Count() } ).ToDictionaryAsync( g => g.Key, g => g.Count );
		var chosen = DateOnly.TryParseExact( date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed ) ? parsed : today;
		if ( !Staff && ( chosen < today || chosen > today.AddDays( row.BookingWindowDays ) ) ) chosen = today;

		var day = await CourtDay.LoadAsync( db, row, chosen );
		var timeOfDay = TimeOnly.FromDateTime( now );
		var from = chosen == today ? timeOfDay : TimeOnly.MinValue;

		Tabs = [ .. sites.Select( s => ( PublicLayout.Info( s ), counts.GetValueOrDefault( s.Id ) ) ) ];
		Site = PublicLayout.Info( row );
		Courts = counts.GetValueOrDefault( row.Id );
		BookingWindowDays = row.BookingWindowDays;
		Date = chosen;
		IsToday = chosen == today;
		CanBook = Staff && chosen >= today;
		View = view == ScheduleView ? ScheduleView : null;
		Week = WeekStrip.For( row.Code, chosen, today, row.BookingWindowDays, Staff, View );
		Lines = chosen < today ? new Availability.Lines( [], Staff, false ) : new Availability.Lines( Availability.Columns( day, from ), Staff, Staff && Availability.AnyOpen( day, from ) );
		Open = OpenTimes.For( day, IsToday ? timeOfDay : null );

		if ( !day.Hours.Ranges.Any( r => r.Closes > from ) ) Closed = await ClosedTextAsync( row, day.Hours, chosen );

		if ( View is not null )
		{
			var items = Staff ? await StaffBookings.ListAsync( db, row.Id, chosen ) : CourtSchedule.Public( day );
			Schedule = CourtSchedule.For( day, items, IsToday ? timeOfDay : null, Staff, Staff && BookingDialog.CanChange( chosen, now, BooksAnyStart ), IsToday && !BooksAnyStart ? BookingDialog.CurrentSlot( now ) : null );
		}

		if ( Staff ) Payments = await PaymentNeeded.ListAsync( db, row.Id, chosen );

		if ( Staff && int.TryParse( Request.Query[ "again" ], out var again ) )
		{
			var original = await BookingHistory.WithParts( db ).AsNoTracking().SingleOrDefaultAsync( b => b.Id == again && b.SiteId == row.Id && b.CancelledAt == null );

			if ( original is not null )
			{
				AgainId = original.Id;
				AgainSay = $"{BookingSave.Say( original )}, {original.Date.ToString( "dddd, MMMM d", CultureInfo.InvariantCulture )}";

				// Only a page inside this site's admin, so the link can't send staff elsewhere.
				var back = Request.Query[ "back" ].ToString();
				if ( Url.IsLocalUrl( back ) && back.StartsWith( $"{Request.PathBase}/admin/", StringComparison.OrdinalIgnoreCase ) ) BackUrl = back;
			}
		}

		if ( Staff && IsToday )
		{
			CanReopen = await CloseNow.IsClosedAsync( db, row.Id, today );
			CanCloseNow = !CanReopen && day.Hours.Ranges.Any( r => r.Closes > TimeOnly.FromTimeSpan( TimeSpan.FromMinutes( BookingDialog.CurrentSlot( now ) ) ) );
		}

		return true;
	}

	private async Task<string> ClosedTextAsync( Site row, SiteHours.Day day, DateOnly date )
	{
		var why = day.Reason is null ? "" : $": {day.Reason}";

		if ( day.IsOpen ) return $"Closed for the rest of the day{why}";

		var hours = await SiteHours.LoadAsync( db, date, date.AddDays( HomeHero.LookAheadDays ) );
		var reopens = HomeHero.NextOpen( hours, row.Id, date );
		var closed = day.InSeason ? $"Closed {date:dddd}{why}" : "Closed for the season";

		return reopens is { } next ? $"{closed} · reopens {next:dddd, MMMM d}" : closed;
	}
}
