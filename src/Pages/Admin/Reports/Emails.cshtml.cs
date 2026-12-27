using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Courts;

namespace Rtc.Web.Pages.Admin.Reports;

public sealed class EmailsModel( RtcDbContext db, EmailOutbox outbox, TimeProvider time, Microsoft.Extensions.Options.IOptionsMonitor<RtcOptions> options ) : PageModel
{
	public const string Title = "Booking Emails";
	public const int PageSize = 25;
	public const string HeldStatus = "Held";

	public sealed record HeldRow( int Id, int BookingId, int SiteId, string Name, string? Email, bool Deleted, DateTime ChangedAt, DateTime HoldUntil );

	/// <summary>An <see cref="OutboxStatus"/> name or <see cref="HeldStatus"/>; blank for every status.</summary>
	[BindProperty( SupportsGet = true, Name = "status" )]
	public string? StatusName { get; set; }
	/// <summary>Part of the recipient's name or address, or of the subject.</summary>
	[BindProperty( SupportsGet = true, Name = "who" )]
	public string? Who { get; set; }
	[BindProperty( SupportsGet = true, Name = "p" )]
	public int PageNumber { get; set; } = 1;

	public IReadOnlyList<Site> Sites { get; private set; } = [];
	public IReadOnlyList<OutboxEmail> Rows { get; private set; } = [];
	public IReadOnlyList<HeldRow> HeldRows { get; private set; } = [];
	public int Total { get; private set; }
	public int Held { get; private set; }
	public bool HeldOnly => StatusName == HeldStatus;
	public int Failed { get; private set; }
	public int Pages => Math.Max( 1, (int)Math.Ceiling( Total / (double)PageSize ) );
	public ListPaging Paging => new( PageNumber, Pages, PageNumber > 1 ? PageUrl( PageNumber - 1 ) : null, PageNumber < Pages ? PageUrl( PageNumber + 1 ) : null );

	public async Task<IActionResult> OnGetAsync()
	{
		if ( !ModelState.IsValid || PageNumber < 1 ) return BadRequest();

		OutboxStatus? status = null;
		if ( !string.IsNullOrEmpty( StatusName ) && !HeldOnly )
		{
			if ( !Enum.TryParse<OutboxStatus>( StatusName, out var parsed ) || !Enum.IsDefined( parsed ) ) return BadRequest();
			status = parsed;
		}

		Sites = await db.Sites.AsNoTracking().OrderBy( s => s.Id ).ToListAsync();
		Held = await db.EmailHolds.CountAsync();
		Failed = await db.OutboxEmails.CountAsync( e => e.Status == OutboxStatus.Failed );

		Who = FormValues.Text( Who );

		if ( status is null )
		{
			var holds =
				from h in db.EmailHolds
				join m in db.Members on h.MemberId equals m.Id
				select new { h, m };
			if ( Who is { } name )
			{
				var like = $"%{name}%";
				holds = holds.Where( x => EF.Functions.Like( x.m.FirstName + " " + x.m.LastName, like ) || EF.Functions.Like( x.m.Email!, like ) );
			}
			HeldRows = await holds
				.OrderBy( x => x.h.HoldUntil ).ThenBy( x => x.h.Id )
				.Select( x => new HeldRow( x.h.Id, x.h.BookingId, x.h.SiteId, x.m.FirstName + " " + x.m.LastName, x.m.Email, x.h.After == null, x.h.ChangedAt, x.h.HoldUntil ) )
				.ToListAsync();
		}
		if ( HeldOnly ) return Page();

		var rows = db.OutboxEmails.AsNoTracking();
		if ( status is { } only ) rows = rows.Where( e => e.Status == only );
		if ( Who is { } who )
		{
			var like = $"%{who}%";
			rows = rows.Where( e => EF.Functions.Like( e.To, like ) || EF.Functions.Like( e.ToName!, like ) || EF.Functions.Like( e.Subject, like ) );
		}

		Total = await rows.CountAsync();
		if ( PageNumber > Pages ) return LocalRedirect( PageUrl( Pages ) );
		Rows = await rows.OrderByDescending( e => e.Id ).Skip( ( PageNumber - 1 ) * PageSize ).Take( PageSize ).ToListAsync();

		return Page();
	}

	public async Task<IActionResult> OnPostRetryAsync( int id )
	{
		var email = await db.OutboxEmails.SingleOrDefaultAsync( e => e.Id == id );
		if ( email is null ) return NotFound();

		if ( email.Status == OutboxStatus.Failed )
		{
			email.Status = OutboxStatus.Pending;
			email.Attempts = 0;
			email.NextTry = ClubTime.Now( time );
			await db.SaveChangesAsync();
			outbox.Wake();
			TempData[ "Message" ] = $"Sending the email to {email.ToName ?? email.To} again.";
		}

		return LocalRedirect( PageUrl( PageNumber ) );
	}

	public async Task<IActionResult> OnPostSendNowAsync( int id )
	{
		var hold = await db.EmailHolds.SingleOrDefaultAsync( h => h.Id == id );
		if ( hold is null )
		{
			TempData[ "Message" ] = "That change was already released.";
			return LocalRedirect( PageUrl( PageNumber ) );
		}

		var now = ClubTime.Now( time );
		hold.HoldUntil = now;
		await db.SaveChangesAsync();
		await BookingEmails.ReleaseAsync( db, options.CurrentValue, now, all: false );
		outbox.Wake();
		TempData[ "Message" ] = "Sending now. If nothing changed overall, no email is sent.";

		return LocalRedirect( PageUrl( PageNumber ) );
	}

	public string SiteName( int siteId ) => Sites.FirstOrDefault( s => s.Id == siteId )?.Name ?? "";

	public string TrailUrl( int bookingId ) => Url.Page( "/Admin/Reports/BookingAudit", new { site = AdminSite.Club, booking = bookingId } )!;

	private string PageUrl( int page ) => Url.Page( "/Admin/Reports/Emails", new
	{
		site = AdminSite.Club,
		status = string.IsNullOrEmpty( StatusName ) ? null : StatusName,
		who = string.IsNullOrEmpty( Who ) ? null : Who,
		p = page == 1 ? (int?)null : page
	} )!;
}
