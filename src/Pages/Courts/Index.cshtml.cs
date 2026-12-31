using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Rtc.Web.Pages.Account;
using Rtc.Web.Pages.Home;
using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.Courts;

public sealed class CourtsModel( RtcDbContext db, TimeProvider time, EmailOutbox email, IOptionsMonitor<RtcOptions> options ) : PageModel
{
	public const string ScheduleView = "schedule";
	public const string OpenView = "open";

	/// <summary>What the page's 2-minute timer redraws: the 60/90-Min lines, and Open Times (or why there are none) or the Full Schedule.</summary>
	/// <param name="MemberText">A signed-in member's line under the lede; null for anyone else.</param>
	/// <param name="LimitText">A member at their limit: what booking shows instead of the dialog.</param>
	public sealed record Refresh( Availability.Lines Lines, OpenTimes.View? Open, string? Closed, CourtSchedule.View? Schedule, IReadOnlyList<PaymentNeeded.Item> Payments, IReadOnlyList<ClosingNotices.Item> Closings, string? MemberText, string? LimitText, IReadOnlyList<MemberNotices.Item> Confirms, IReadOnlyList<MemberBookings.Mine> Mine, UpcomingDropIns.View? DropIns, IReadOnlyList<MemberNotices.Guest> Guests );

	public sealed record ConfirmInput( int BookingId );

	public sealed record HoldInput( int BookingId, bool Saved, IReadOnlyList<BookingEmails.Paused>? Paused );

	/// <param name="Coming">I Am Coming; false is I Have to Cancel.</param>
	public sealed record AttendInput( int BookingId, bool Coming );

	/// <param name="PaidBy">A <see cref="PaymentMethod"/> name; Charge needs <paramref name="PayerId"/>.</param>
	/// <param name="PayerId">The member paying for the guest; null when they paid themselves.</param>
	public sealed record PaidInput( int? PlayerId, string? PaidBy, int? MachineBookingId = null, int? PayerId = null );

	/// <summary>Signed in with the Bookings policy: every name, the Full Schedule switch, quick-book and any date (RTC-04).</summary>
	public bool Staff { get; private set; }

	/// <summary>Both sites, Indoor first, with their active court counts, for the site tabs.</summary>
	public IReadOnlyList<(PublicLayout.SiteInfo Site, int Courts)> Tabs { get; private set; } = [];

	public PublicLayout.SiteInfo Site { get; private set; } = null!;

	public int Courts { get; private set; }

	public int BookingWindowDays { get; private set; }

	public DateOnly Date { get; private set; }

	public bool IsToday { get; private set; }

	/// <summary>Staff on a day they can still change (see <see cref="BookingDialog.CanChange"/>), or a member of the site: quick-book and the Full Schedule's open slots open the booking dialog.</summary>
	public bool CanBook { get; private set; }

	/// <summary>A signed-in member (not staff): their reservations at this site; null for anyone else.</summary>
	public MemberBookings.Status? Member { get; private set; }

	/// <summary>A signed-in member's My Bookings at every site; empty for the public and staff who aren't members.</summary>
	public IReadOnlyList<MemberBookings.Mine> Mine { get; private set; } = [];

	/// <summary>My Bookings is the first site tab rather than a table above them.</summary>
	public bool MineTab => Mine.Count >= MemberBookings.TabRows;

	/// <summary>My Bookings shows a Site column: more than one site is open or listed.</summary>
	public bool MineSites { get; private set; }

	/// <summary>A member at the site already holding <see cref="Site.MaxActivePublicBookings"/>: booking shows this instead of the dialog.</summary>
	public string? LimitText => Member?.Limit( Site.Name );

	public string? View { get; private set; }
	public bool ShowsSchedule => View != OpenView;
	public DateOnly Today { get; private set; }
	public DateOnly FirstDate => Staff ? WeekStrip.FirstDate : Today;
	public DateOnly LastDate => Staff ? WeekStrip.LastDate : WeekStrip.PublicLastDate( Today );

	public WeekStrip.View Week { get; private set; } = null!;

	public Availability.Lines Lines { get; private set; } = null!;

	/// <summary>Null when the site is closed that day or for the rest of it; <see cref="Closed"/> says which.</summary>
	public OpenTimes.View? Open { get; private set; }

	/// <summary>"Closed for the rest of the day", "Closed for the season · reopens May 16"; null while open.</summary>
	public string? Closed { get; private set; }

	public CourtSchedule.View? Schedule { get; private set; }

	/// <summary>Signed in as a member of the site, or as staff who are also one: drop-ins offer I Am Coming or I Have to Cancel.</summary>
	public bool Attends { get; private set; }

	/// <summary>Under the 60/90-Min lines whatever day is shown: Upcoming Drop Ins, or Today's Drop Ins for staff who aren't members.</summary>
	public UpcomingDropIns.View? DropIns { get; private set; }

	/// <summary>Staff only: the day's players not yet paid, for the Payment Needed callout; empty for the public.</summary>
	public IReadOnlyList<PaymentNeeded.Item> Payments { get; private set; } = [];

	/// <summary>Staff only: the day's member reservations not yet confirmed; empty for anyone else.</summary>
	public IReadOnlyList<MemberNotices.Item> Confirms { get; private set; } = [];

	/// <summary>Staff only: the day's reservations whose member is bringing guests; empty for anyone else.</summary>
	public IReadOnlyList<MemberNotices.Guest> Guests { get; private set; } = [];

	/// <summary>Staff only: the day's bookings a closure left outside open hours; empty for the public.</summary>
	public IReadOnlyList<ClosingNotices.Item> Closings { get; private set; } = [];

	/// <returns>This page for the same site and day, with <paramref name="view"/>; app-relative.</returns>
	public string PathFor( string siteCode, string? view ) => WeekStrip.Path( siteCode, Date, Today, view );

	/// <returns>The Full Schedule button's tooltip while players are unpaid.</returns>
	public static string PaymentsTip( int unpaid ) => unpaid == 1
		? "There's 1 payment to collect. Open the Full Schedule for the Payment Needed list."
		: $"There are {unpaid} payments to collect. Open the Full Schedule for the Payment Needed list.";

	/// <returns>This page for today, in the same site and view; app-relative.</returns>
	public string TodayPath( string siteCode ) => WeekStrip.Path( siteCode, Today, Today, View );

	public override void OnPageHandlerExecuting( Microsoft.AspNetCore.Mvc.Filters.PageHandlerExecutingContext context )
	{
		if ( !options.CurrentValue.ShowsCourts( User ) ) context.Result = NotFound();
	}

	public async Task<IActionResult> OnGetAsync( string site, string? date, string? view )
	{
		if ( !await LoadAsync( site, date, view ) ) return NotFound();

		return Page();
	}

	public async Task<IActionResult> OnGetRefreshAsync( string site, string? date, string? view )
	{
		if ( !await LoadAsync( site, date, view ) ) return NotFound();

		return new JsonResult( new Refresh( Lines, Open, Closed, Schedule, Payments, Closings, Member?.Text( Site.Name ), LimitText, Confirms, [ .. Mine.Select( m => m with { Path = Url.Content( m.Path ) } ) ], DropIns, Guests ) );
	}

	/// <summary>The booking dialog's day: open and booked half hours, rates, ball machines and the busiest members; with <paramref name="booking"/>, that booking for Edit Booking, or read-only.</summary>
	/// <param name="names">Record Who Showed Up: the slim dialog for the booking.</param>
	public async Task<IActionResult> OnGetDialogAsync( string site, string? date, int? booking, bool names )
	{
		if ( await SiteAsync( site ) is not { } row ) return NotFound();

		var now = ClubTime.Now( time );

		if ( !User.MakesBookings() )
		{
			if ( await MemberAsync( row, now ) is not { } member ) return StatusCode( StatusCodes.Status403Forbidden );

			var day = DateOnly.TryParseExact( date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var on ) ? on : DateOnly.FromDateTime( now );
			return await MemberBooking.DialogAsync( db, row, member, day, booking, now ) is { } mine ? new JsonResult( mine ) : NotFound();
		}

		if ( booking is { } id )
		{
			var moveTo = DateOnly.TryParseExact( date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day ) ? day : (DateOnly?)null;
			if ( moveTo is { } to && ( to < DateOnly.FromDateTime( now ) || to > WeekStrip.LastDate ) ) return BadRequest();

			return await BookingDialog.LoadBookingAsync( db, row, id, now, IsAdmin, names, moveTo ) is { } view ? new JsonResult( view ) : NotFound();
		}

		var chosen = DateOnly.TryParseExact( date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed ) ? parsed : DateOnly.FromDateTime( now );

		return new JsonResult( await BookingDialog.LoadAsync( db, row, chosen, now ) );
	}

	/// <summary>Staff's Edit Booking opened: its booking's emails wait while it's open.</summary>
	public async Task<IActionResult> OnPostHoldAsync( string site, [FromBody] ConfirmInput? input )
	{
		if ( !User.MakesBookings() ) return StatusCode( StatusCodes.Status403Forbidden );
		if ( input is null ) return BadRequest();
		if ( await SiteAsync( site ) is null ) return NotFound();

		return new JsonResult( await BookingEmails.PauseAsync( db, input.BookingId, ClubTime.Now( time ) ) );
	}

	/// <summary>Staff's Edit Booking closed, saved or not.</summary>
	public async Task<IActionResult> OnPostUnholdAsync( string site, [FromBody] HoldInput? input )
	{
		if ( !User.MakesBookings() ) return StatusCode( StatusCodes.Status403Forbidden );
		if ( input?.Paused is null ) return BadRequest();
		if ( await SiteAsync( site ) is null ) return NotFound();

		if ( await BookingEmails.ResumeAsync( db, input.BookingId, input.Paused, input.Saved, ClubTime.Now( time ) ) ) email.Wake();
		return new NoContentResult();
	}

	/// <summary>The Players picker's search, busiest first.</summary>
	public async Task<IActionResult> OnGetMembersAsync( string site, string? q )
	{
		if ( await SiteAsync( site ) is not { } row ) return NotFound();
		if ( !User.MakesBookings() ) return User.MemberId() is not { } me ? StatusCode( StatusCodes.Status403Forbidden ) : new JsonResult( await MemberBooking.SearchAsync( db, row, q, me ) );

		return new JsonResult( await BookingMembers.SearchAsync( db, q, ClubTime.Today( time ), row.Id ) );
	}

	public async Task<IActionResult> OnPostSaveAsync( string site, [FromBody] BookingSave.Input? input )
	{
		if ( input is null ) return BadRequest();
		if ( await SiteAsync( site ) is not { } row ) return NotFound();

		if ( !User.MakesBookings() )
		{
			var now = ClubTime.Now( time );
			return await ActorAsync( row, now ) is { } actor ? new JsonResult( await MemberBooking.SaveAsync( db, email, Bcc, row, input, actor, now ) ) : StatusCode( StatusCodes.Status403Forbidden );
		}

		var staff = User.FindFirstValue( ClaimTypes.Email )!;
		return new JsonResult( await BookingSave.SaveAsync( db, email, row, input, staff, ClubTime.Now( time ), IsAdmin, BookingAudits.Account( User ) ) );
	}

	/// <summary>Record Who Showed Up's Save.</summary>
	public async Task<IActionResult> OnPostAttendanceAsync( string site, [FromBody] BookingSave.AttendanceInput? input )
	{
		if ( !User.MakesBookings() ) return StatusCode( StatusCodes.Status403Forbidden );
		if ( input?.Players is null ) return BadRequest();
		if ( await SiteAsync( site ) is not { } row ) return NotFound();
		return new JsonResult( await BookingSave.RecordNamesAsync( db, row, input, User.FindFirstValue( ClaimTypes.Email )!, BookingAudits.Account( User ), ClubTime.Now( time ), IsAdmin, email ) );
	}

	/// <summary>Release Part of Booking's slice of a Class / Program booking.</summary>
	public async Task<IActionResult> OnGetReleaseAsync( string site, int booking )
	{
		if ( !User.MakesBookings() ) return StatusCode( StatusCodes.Status403Forbidden );
		if ( await SiteAsync( site ) is not { } row ) return NotFound();
		return await BookingRelease.LoadAsync( db, row, booking, ClubTime.Now( time ), IsAdmin ) is { } opened ? new JsonResult( opened ) : NotFound();
	}

	public async Task<IActionResult> OnPostReleaseAsync( string site, [FromBody] BookingRelease.Input? input )
	{
		if ( !User.MakesBookings() ) return StatusCode( StatusCodes.Status403Forbidden );
		if ( input?.Released is null ) return BadRequest();
		if ( await SiteAsync( site ) is not { } row ) return NotFound();
		return new JsonResult( await BookingRelease.ReleaseAsync( db, email, row, input, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ), IsAdmin, BookingAudits.Account( User ) ) );
	}

	/// <summary>A drop on the staff Full Schedule, and its Undo.</summary>
	public async Task<IActionResult> OnPostMoveAsync( string site, [FromBody] BookingMove.Input? input )
	{
		if ( input is null ) return BadRequest();
		if ( await SiteAsync( site ) is not { } row ) return NotFound();

		if ( !User.MakesBookings() )
		{
			var now = ClubTime.Now( time );
			return await ActorAsync( row, now ) is { } actor ? new JsonResult( await MemberBooking.MoveAsync( db, email, Bcc, row, input, actor, now ) ) : StatusCode( StatusCodes.Status403Forbidden );
		}

		return new JsonResult( await BookingMove.MoveAsync( db, email, row, input, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ), IsAdmin, BookingAudits.Account( User ) ) );
	}

	/// <summary>Edit Booking's trash can: deletes the booking, with the confirm's Reason for the audit row.</summary>
	public async Task<IActionResult> OnPostDeleteAsync( string site, [FromBody] BookingSave.DeleteInput? input )
	{
		if ( input is null ) return BadRequest();
		if ( await SiteAsync( site ) is not { } row ) return NotFound();

		if ( !User.MakesBookings() )
		{
			var now = ClubTime.Now( time );
			return await ActorAsync( row, now ) is { } actor ? new JsonResult( await MemberBooking.CancelAsync( db, email, Bcc, row, input.BookingId, actor, now ) ) : StatusCode( StatusCodes.Status403Forbidden );
		}

		return new JsonResult( await BookingSave.DeleteAsync( db, row, input.BookingId, BookingRepeat.ParseScope( input.Scope ), User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ), IsAdmin, BookingAudits.Account( User ), input.Reason, email: email ) );
	}

	/// <summary>A member's I Am Coming or I Have to Cancel on a drop-in class; staff who are also members too.</summary>
	public async Task<IActionResult> OnPostAttendAsync( string site, [FromBody] AttendInput? input )
	{
		if ( input is null ) return BadRequest();
		if ( await SiteAsync( site ) is not { } row ) return NotFound();

		var now = ClubTime.Now( time );
		if ( await SelfAsync( row, now ) is not { } member ) return StatusCode( StatusCodes.Status403Forbidden );

		return new JsonResult( input.Coming
			? await MemberBooking.JoinAsync( db, email, Bcc, row, input.BookingId, member, BookingAudits.Account( User ), now )
			: await MemberBooking.LeaveAsync( db, email, Bcc, row, input.BookingId, member, BookingAudits.Account( User ), now ) );
	}

	/// <summary>A member's Remove Me From Booking on someone else's reservation.</summary>
	public async Task<IActionResult> OnPostRemoveMeAsync( string site, [FromBody] ConfirmInput? input )
	{
		if ( input is null ) return BadRequest();
		if ( await SiteAsync( site ) is not { } row ) return NotFound();

		var now = ClubTime.Now( time );
		if ( User.MakesBookings() || await MemberAsync( row, now ) is not { } member ) return StatusCode( StatusCodes.Status403Forbidden );

		return new JsonResult( await MemberBooking.RemoveMeAsync( db, email, Bcc, row, input.BookingId, member, BookingAudits.Account( User ), now ) );
	}

	/// <summary>Closing Notifications' Cancel Booking: deletes that date of the booking, no confirm, with the closure reason on its audit row.</summary>
	public async Task<IActionResult> OnPostClosingCancelAsync( string site, [FromBody] BookingSave.DeleteInput? input )
	{
		if ( !User.MakesBookings() ) return StatusCode( StatusCodes.Status403Forbidden );
		if ( input is null ) return BadRequest();
		if ( await SiteAsync( site ) is not { } row ) return NotFound();

		return new JsonResult( await BookingSave.DeleteAsync( db, row, input.BookingId, BookingRepeat.Scope.One, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ), IsAdmin, BookingAudits.Account( User ), ClosingNotices.CancelReason, byClosure: true, email: email ) );
	}

	/// <summary>Confirm Member Reservations' Confirm Booking.</summary>
	public async Task<IActionResult> OnPostConfirmAsync( string site, [FromBody] ConfirmInput? input )
	{
		if ( !User.MakesBookings() ) return StatusCode( StatusCodes.Status403Forbidden );
		if ( input is null ) return BadRequest();
		if ( await SiteAsync( site ) is not { } row ) return NotFound();

		return await MemberNotices.ConfirmAsync( db, row.Id, input.BookingId, User.FindFirstValue( ClaimTypes.Email )!, BookingAudits.Account( User ), ClubTime.Now( time ) ) ? new NoContentResult() : NotFound();
	}

	/// <summary>Payment Needed's menu: sets one player's Paid in place.</summary>
	public async Task<IActionResult> OnPostPaidAsync( string site, [FromBody] PaidInput? input )
	{
		if ( !User.MakesBookings() ) return StatusCode( StatusCodes.Status403Forbidden );
		if ( input is null || ( input.PlayerId is null ) == ( input.MachineBookingId is null ) || BookingParts.Method( input.PaidBy ) is not { } paidBy
			|| paidBy == PaymentMethod.Charge && input.PayerId is null || input.MachineBookingId is not null && input.PayerId is not null ) return BadRequest();

		var staff = User.FindFirstValue( ClaimTypes.Email )!;
		var now = ClubTime.Now( time );
		var set = input.MachineBookingId is { } bookingId
			? await PaymentNeeded.SetMachineAsync( db, site.ToLowerInvariant(), bookingId, paidBy, staff, BookingAudits.Account( User ), now )
			: await PaymentNeeded.SetAsync( db, site.ToLowerInvariant(), input.PlayerId!.Value, paidBy, staff, BookingAudits.Account( User ), now, input.PayerId );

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

	public const string RainPlanDemoReason = "All lessons moved to Indoor Site due to rain.";

	/// <summary>The Rain Plan flyer in Media's Misc folder, shown in Home's Rain Plan box.</summary>
	public const string RainPlanImage = "RainPlan.Thumb.jpg";

	/// <summary>Demo only (RTC-11 "Rain plan"): closes Outdoor 8am-12pm today with the rain reason, then shows Home.</summary>
	public async Task<IActionResult> OnPostRainPlanAsync( string site )
	{
		if ( !User.MakesBookings() ) return StatusCode( StatusCodes.Status403Forbidden );
		if ( await SiteAsync( Admin.AdminSite.Outdoor ) is not { } outdoor ) return NotFound();

		var today = DateOnly.FromDateTime( ClubTime.Now( time ) );

		if ( !await RainPlanQuery( db, today ).AnyAsync() )
		{
			db.SiteExceptions.Add( new SiteException
			{
				SiteId = outdoor.Id,
				Kind = SiteExceptionKind.Closed,
				FirstDate = today,
				LastDate = today,
				Opens = new TimeOnly( 8, 0 ),
				Closes = new TimeOnly( 12, 0 ),
				Reason = RainPlanDemoReason
			} );
			await db.SaveChangesAsync();
		}

		return LocalRedirect( "~/" );
	}

	/// <summary>Demo only: deletes today's Rain Plan closure, then shows Home.</summary>
	public async Task<IActionResult> OnPostEndRainPlanAsync( string site )
	{
		if ( !User.MakesBookings() ) return StatusCode( StatusCodes.Status403Forbidden );

		db.SiteExceptions.RemoveRange( await RainPlanQuery( db, DateOnly.FromDateTime( ClubTime.Now( time ) ) ).ToListAsync() );
		await db.SaveChangesAsync();

		return LocalRedirect( "~/" );
	}

	/// <returns>Today's demo Rain Plan closure, if the Rain Plan is on.</returns>
	public static IQueryable<SiteException> RainPlanQuery( RtcDbContext db, DateOnly today ) =>
		db.SiteExceptions.Where( e => e.Site.Code == Admin.AdminSite.Outdoor && e.FirstDate == today && e.Reason == RainPlanDemoReason );

	/// <summary>Admin changes bookings on any past day; other staff only in the last <see cref="BookingDialog.StaffPastDays"/>.</summary>
	private bool IsAdmin => User.IsInRole( nameof( StaffRole.Admin ) );

	private string Bcc => options.CurrentValue.Email.BookingsBcc;

	private async Task<MemberBookings.Status?> MemberAsync( Site row, DateTime now ) =>
		User.MemberId() is { } id ? await MemberBookings.StatusAsync( db, row, id, now ) : null;

	/// <returns>The signed-in member, or the membership of signed-in staff.</returns>
	private async Task<MemberBookings.Status?> SelfAsync( Site row, DateTime now )
	{
		if ( User.Identity?.IsAuthenticated != true ) return null;

		return User.MemberId() is not null ? await MemberAsync( row, now )
			: await MemberPrincipal.FindAsync( db, User.FindFirstValue( ClaimTypes.Email ) ) is { } member ? await MemberBookings.StatusAsync( db, row, member.Id, now ) : null;
	}

	private async Task<MemberBooking.Actor?> ActorAsync( Site row, DateTime now ) =>
		await MemberAsync( row, now ) is { } member ? new MemberBooking.Actor( member, User.FindFirstValue( ClaimTypes.Email )!, BookingAudits.Account( User ) ) : null;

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
		Member = Staff ? null : await MemberAsync( row, now );
		var self = Member;
		if ( Member is { } signedIn ) Mine = await MemberBookings.MineAsync( db, sites, row.Id, signedIn.MemberId, now );
		else if ( User.Identity?.IsAuthenticated == true )
		{
			var email = User.FindFirstValue( ClaimTypes.Email );
			var alsoMember = await MemberPrincipal.FindAsync( db, email );
			var proSlug = StaffPrincipal.Find( options.CurrentValue, email )?.Pro;
			var instructor = string.IsNullOrWhiteSpace( proSlug ) ? null : await db.Pros.AsNoTracking().Where( p => p.Slug == proSlug.Trim() ).Select( p => p.Name ).SingleOrDefaultAsync();
			if ( alsoMember is not null ) self = await MemberBookings.StatusAsync( db, row, alsoMember.Id, now );
			if ( alsoMember is not null || instructor is not null )
				Mine = await MemberBookings.MineAsync( db, sites, row.Id, alsoMember?.Id, now, staff: true, staffEdits: Staff, instructor: instructor );
		}
		Today = today;
		BookingWindowDays = row.BookingWindowDays;

		var counts = await db.Courts.AsNoTracking().Where( c => c.Active ).GroupBy( c => c.SiteId ).Select( g => new { g.Key, Count = g.Count() } ).ToDictionaryAsync( g => g.Key, g => g.Count );
		var chosen = DateOnly.TryParseExact( date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed ) ? parsed : today;
		if ( chosen < FirstDate || chosen > LastDate ) chosen = today;

		var day = await CourtDay.LoadAsync( db, row, chosen );
		var timeOfDay = TimeOnly.FromDateTime( now );
		var from = chosen == today ? timeOfDay : TimeOnly.MinValue;

		var soon = await SiteHours.LoadAsync( db, today, today.AddDays( HomeHero.CourtsLeadDays ) );
		var open = sites.Where( s => soon.For( s.Id, today ).InSeason || Enumerable.Range( 0, HomeHero.CourtsLeadDays + 1 ).Any( d => soon.For( s.Id, today.AddDays( d ) ).IsOpen ) ).ToList();
		Tabs = [ .. sites.Where( s => s == row || Staff || open.Contains( s ) ).Select( s => ( PublicLayout.Info( s ), counts.GetValueOrDefault( s.Id ) ) ) ];
		MineSites = open.Count > 1 || Mine.Select( m => m.Site ).Distinct().Count() > 1;
		Site = PublicLayout.Info( row );
		Courts = counts.GetValueOrDefault( row.Id );
		Date = chosen;
		IsToday = chosen == today;
		CanBook = Staff ? BookingDialog.CanChange( chosen, now, IsAdmin ) : Member is { SiteMember: true } && chosen <= today.AddDays( row.BookingWindowDays );
		View = view?.ToLowerInvariant() switch { OpenView => OpenView, ScheduleView => ScheduleView, _ => null };
		Lines = chosen < today && !CanBook ? new Availability.Lines( [], CanBook ) : new Availability.Lines( Availability.Columns( day, from ), CanBook );

		if ( !day.Hours.Ranges.Any( r => r.Closes > from ) ) Closed = await ClosedTextAsync( row, day.Hours, chosen );

		Attends = self is { SiteMember: true };
		DropIns = Staff ? await UpcomingDropIns.StaffAsync( db, row, now, self ) : await UpcomingDropIns.UpcomingAsync( db, row, now, self, self is null ? Site.PhoneHref : null );

		if ( ShowsSchedule )
		{
			var items = Staff ? await StaffBookings.ListAsync( db, row.Id, chosen )
				: Member is { } member ? await MemberBookings.ItemsAsync( db, day, row, member, now )
				: CourtSchedule.Public( day );
			var earliest = Member is not null && IsToday ? BookingDialog.CurrentSlot( now ) : (int?)null;
			Schedule = CourtSchedule.For( day, items, IsToday ? timeOfDay : null, Staff, Staff && CanBook, earliest, Staff && BookingDialog.CanRecord( chosen, now, IsAdmin ), today, Member is not null, Staff || Member is not null ? null : Site.PhoneHref );
		}
		else Open = OpenTimes.For( day, IsToday ? timeOfDay : null );

		if ( Staff )
		{
			Confirms = await MemberNotices.ListAsync( db, row.Id, chosen );
			Guests = await MemberNotices.GuestsAsync( db, row.Id, chosen );
			Payments = await PaymentNeeded.ListAsync( db, row.Id, chosen );
			Closings = await ClosingNotices.ListAsync( db, row.Id, chosen );
		}

		Week = WeekStrip.For( row.Code, chosen, today, Staff, View );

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
