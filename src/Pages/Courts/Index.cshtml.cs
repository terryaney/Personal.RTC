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
	public const string OpenView = "open";

	/// <summary>What the page's 2-minute timer redraws: the 60/90-Min lines, and Open Times (or why there are none) or the Full Schedule.</summary>
	public sealed record Refresh( Availability.Lines Lines, OpenTimes.View? Open, string? Closed, CourtSchedule.View? Schedule, IReadOnlyList<PaymentNeeded.Item> Payments, IReadOnlyList<ClosingNotices.Item> Closings );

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

	/// <summary>Staff on a day they can still change (see <see cref="BookingDialog.CanChange"/>): quick-book, Book Other Time and the Full Schedule's open slots open the booking dialog.</summary>
	public bool CanBook { get; private set; }

	public string? View { get; private set; }
	public bool ShowsSchedule => View != OpenView;
	public DateOnly Today { get; private set; }
	public DateOnly FirstDate => Staff ? WeekStrip.FirstDate : Today;
	public DateOnly LastDate => Staff ? WeekStrip.LastDate : Today.AddDays( BookingWindowDays );

	public WeekStrip.View Week { get; private set; } = null!;

	public Availability.Lines Lines { get; private set; } = null!;

	/// <summary>Null when the site is closed that day or for the rest of it; <see cref="Closed"/> says which.</summary>
	public OpenTimes.View? Open { get; private set; }

	/// <summary>"Closed for the rest of the day", "Closed for the season · reopens May 16"; null while open.</summary>
	public string? Closed { get; private set; }

	public CourtSchedule.View? Schedule { get; private set; }

	/// <summary>Staff only: the day's players not yet paid, for the Payment Needed callout; empty for the public.</summary>
	public IReadOnlyList<PaymentNeeded.Item> Payments { get; private set; } = [];

	/// <summary>Staff only: the day's bookings a closure left outside open hours; empty for the public.</summary>
	public IReadOnlyList<ClosingNotices.Item> Closings { get; private set; } = [];

	/// <summary>Staff on today, with open time left: the staff bar offers Close Now.</summary>
	public bool CanCloseNow { get; private set; }

	/// <summary>Staff on today, after Close Now: the staff bar offers Reopen.</summary>
	public bool CanReopen { get; private set; }

	/// <returns>This page for the same site and day, with <paramref name="view"/>; app-relative.</returns>
	public string PathFor( string siteCode, string? view ) => WeekStrip.Path( siteCode, Date, Today, view );

	/// <returns>The Full Schedule button's tooltip while players are unpaid.</returns>
	public static string PaymentsTip( int unpaid ) => unpaid == 1
		? "There's 1 payment to collect. Open the Full Schedule for the Payment Needed list."
		: $"There are {unpaid} payments to collect. Open the Full Schedule for the Payment Needed list.";

	/// <returns>This page for today, in the same site and view; app-relative.</returns>
	public string TodayPath( string siteCode ) => WeekStrip.Path( siteCode, Today, Today, View );

	public async Task<IActionResult> OnGetAsync( string site, string? date, string? view )
	{
		if ( !await LoadAsync( site, date, view ) ) return NotFound();

		return Page();
	}

	public async Task<IActionResult> OnGetRefreshAsync( string site, string? date, string? view )
	{
		if ( !await LoadAsync( site, date, view ) ) return NotFound();

		return new JsonResult( new Refresh( Lines, Open, Closed, Schedule, Payments, Closings ) );
	}

	/// <summary>The booking dialog's day: open and booked half hours, rates, ball machines and the busiest members; with <paramref name="booking"/>, that booking for Edit Booking, or read-only.</summary>
	/// <param name="names">Record Who Showed Up: the slim dialog for the booking.</param>
	public async Task<IActionResult> OnGetDialogAsync( string site, string? date, int? booking, bool names )
	{
		if ( !User.MakesBookings() ) return StatusCode( StatusCodes.Status403Forbidden );
		if ( await SiteAsync( site ) is not { } row ) return NotFound();

		var now = ClubTime.Now( time );

		if ( booking is { } id )
		{
			var moveTo = DateOnly.TryParseExact( date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day ) ? day : (DateOnly?)null;
			if ( moveTo is { } to && ( to < DateOnly.FromDateTime( now ) || to > WeekStrip.LastDate ) ) return BadRequest();

			return await BookingDialog.LoadBookingAsync( db, row, id, now, IsAdmin, names, moveTo ) is { } view ? new JsonResult( view ) : NotFound();
		}

		var chosen = DateOnly.TryParseExact( date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed ) ? parsed : DateOnly.FromDateTime( now );

		return new JsonResult( await BookingDialog.LoadAsync( db, row, chosen, now ) );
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
		return new JsonResult( await BookingSave.SaveAsync( db, email, row, input, staff, ClubTime.Now( time ), IsAdmin, BookingAudits.Account( User ) ) );
	}

	/// <summary>Record Who Showed Up's Save.</summary>
	public async Task<IActionResult> OnPostAttendanceAsync( string site, [FromBody] BookingSave.AttendanceInput? input )
	{
		if ( !User.MakesBookings() ) return StatusCode( StatusCodes.Status403Forbidden );
		if ( input?.Players is null ) return BadRequest();
		if ( await SiteAsync( site ) is not { } row ) return NotFound();
		return new JsonResult( await BookingSave.RecordNamesAsync( db, row, input, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ), IsAdmin ) );
	}

	/// <summary>A drop on the staff Full Schedule, and its Undo.</summary>
	public async Task<IActionResult> OnPostMoveAsync( string site, [FromBody] BookingMove.Input? input )
	{
		if ( !User.MakesBookings() ) return StatusCode( StatusCodes.Status403Forbidden );
		if ( input is null ) return BadRequest();
		if ( await SiteAsync( site ) is not { } row ) return NotFound();

		return new JsonResult( await BookingMove.MoveAsync( db, email, row, input, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ), IsAdmin, BookingAudits.Account( User ) ) );
	}

	/// <summary>Edit Booking's trash can: deletes the booking, with the confirm's Reason for the audit row.</summary>
	public async Task<IActionResult> OnPostDeleteAsync( string site, [FromBody] BookingSave.DeleteInput? input )
	{
		if ( !User.MakesBookings() ) return StatusCode( StatusCodes.Status403Forbidden );
		if ( input is null ) return BadRequest();
		if ( await SiteAsync( site ) is not { } row ) return NotFound();

		return new JsonResult( await BookingSave.DeleteAsync( db, row, input.BookingId, BookingRepeat.ParseScope( input.Scope ), User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ), IsAdmin, BookingAudits.Account( User ), input.Reason ) );
	}

	/// <summary>Closing Notifications' Cancel Booking: deletes that date of the booking, no confirm, with the closure reason on its audit row.</summary>
	public async Task<IActionResult> OnPostClosingCancelAsync( string site, [FromBody] BookingSave.DeleteInput? input )
	{
		if ( !User.MakesBookings() ) return StatusCode( StatusCodes.Status403Forbidden );
		if ( input is null ) return BadRequest();
		if ( await SiteAsync( site ) is not { } row ) return NotFound();

		return new JsonResult( await BookingSave.DeleteAsync( db, row, input.BookingId, BookingRepeat.Scope.One, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ), IsAdmin, BookingAudits.Account( User ), ClosingNotices.CancelReason, byClosure: true ) );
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

	/// <summary>Admin changes bookings on any past day; other staff only in the last <see cref="BookingDialog.StaffPastDays"/>.</summary>
	private bool IsAdmin => User.IsInRole( nameof( StaffRole.Admin ) );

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
		Today = today;
		BookingWindowDays = row.BookingWindowDays;

		var counts = await db.Courts.AsNoTracking().Where( c => c.Active ).GroupBy( c => c.SiteId ).Select( g => new { g.Key, Count = g.Count() } ).ToDictionaryAsync( g => g.Key, g => g.Count );
		var chosen = DateOnly.TryParseExact( date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed ) ? parsed : today;
		if ( chosen < FirstDate || chosen > LastDate ) chosen = today;

		var day = await CourtDay.LoadAsync( db, row, chosen );
		var timeOfDay = TimeOnly.FromDateTime( now );
		var from = chosen == today ? timeOfDay : TimeOnly.MinValue;

		Tabs = [ .. sites.Select( s => ( PublicLayout.Info( s ), counts.GetValueOrDefault( s.Id ) ) ) ];
		Site = PublicLayout.Info( row );
		Courts = counts.GetValueOrDefault( row.Id );
		Date = chosen;
		IsToday = chosen == today;
		CanBook = Staff && BookingDialog.CanChange( chosen, now, IsAdmin );
		View = view?.ToLowerInvariant() switch { OpenView => OpenView, ScheduleView => ScheduleView, _ => null };
		Lines = chosen < today && !CanBook ? new Availability.Lines( [], Staff, false ) : new Availability.Lines( Availability.Columns( day, from ), Staff, Staff && Availability.AnyOpen( day, from ) );

		if ( !day.Hours.Ranges.Any( r => r.Closes > from ) ) Closed = await ClosedTextAsync( row, day.Hours, chosen );

		if ( ShowsSchedule )
		{
			var items = Staff ? await StaffBookings.ListAsync( db, row.Id, chosen ) : CourtSchedule.Public( day );
			Schedule = CourtSchedule.For( day, items, IsToday ? timeOfDay : null, Staff, Staff && CanBook, null, Staff && BookingDialog.CanRecord( chosen, now, IsAdmin ), today );
		}
		else Open = OpenTimes.For( day, IsToday ? timeOfDay : null );

		if ( Staff )
		{
			Payments = await PaymentNeeded.ListAsync( db, row.Id, chosen );
			Closings = await ClosingNotices.ListAsync( db, row.Id, chosen );
		}

		if ( Staff && IsToday )
		{
			CanReopen = await CloseNow.IsClosedAsync( db, row.Id, today );
			CanCloseNow = !CanReopen && day.Hours.Ranges.Any( r => r.Closes > TimeOnly.FromTimeSpan( TimeSpan.FromMinutes( BookingDialog.CurrentSlot( now ) ) ) );
		}
		Week = WeekStrip.For( row.Code, chosen, today, row.BookingWindowDays, Staff, View );

		return true;
	}

	private async Task<string> ClosedTextAsync( Site row, SiteHours.Day day, DateOnly date )
	{
		if ( day.IsOpen )
		{
			var closes = day.Ranges.Max( r => r.Closes );
			var cut = day.BeforeClosures.Where( r => r.Closes > closes ).ToList();
			if ( cut.Count == 0 ) return $"Closed for today. Hours ended at {SiteHours.Clock( closes )}.";

			var reasons = day.Exceptions.Where( e => e.Kind == SiteExceptionKind.Closed && e.Closes > closes
				&& cut.Any( r => e.Opens < r.Closes && e.Closes > r.Opens ) && !string.IsNullOrWhiteSpace( e.Reason ) )
				.Select( e => e.Reason!.Trim() ).Distinct();
			var reason = string.Join( "; ", reasons );
			return reason.Length == 0 ? "Closed for the rest of the day" : $"Closed for the rest of the day: {reason}";
		}

		var why = day.Reason is null ? "" : $": {day.Reason}";

		var hours = await SiteHours.LoadAsync( db, date, date.AddDays( HomeHero.LookAheadDays ) );
		var reopens = HomeHero.NextOpen( hours, row.Id, date );
		var closed = day.InSeason ? $"Closed {date:dddd}{why}" : "Closed for the season";

		return reopens is { } next ? $"{closed} · reopens {next:dddd, MMMM d}" : closed;
	}
}
