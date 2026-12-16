using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;

namespace Rtc.Web.Pages.Admin.Reports;

public sealed class BookingAuditModel( RtcDbContext db, TimeProvider time ) : PageModel
{
	public const string Title = "Booking Audit";
	public const int PageSize = 25;

	/// <summary>A site code; blank for both sites.</summary>
	[BindProperty( SupportsGet = true, Name = "location" )]
	public string? Location { get; set; }
	[BindProperty( SupportsGet = true, Name = "from" )]
	public DateOnly? From { get; set; }
	[BindProperty( SupportsGet = true, Name = "through" )]
	public DateOnly? Through { get; set; }
	/// <summary>A <see cref="BookingAuditAction"/> name; blank for every action.</summary>
	[BindProperty( SupportsGet = true, Name = "action" )]
	public string? ActionName { get; set; }
	[BindProperty( SupportsGet = true, Name = "who" )]
	public string? Who { get; set; }
	[BindProperty( SupportsGet = true, Name = "lowered" )]
	public bool Lowered { get; set; }
	/// <summary>Shows one booking's trail, oldest first, instead of the filtered list.</summary>
	[BindProperty( SupportsGet = true, Name = "booking" )]
	public int? BookingId { get; set; }
	[BindProperty( SupportsGet = true, Name = "p" )]
	public int PageNumber { get; set; } = 1;

	public DateOnly FromDate => From ?? ClubTime.Today( time ).AddDays( -6 );
	public DateOnly ThroughDate => Through ?? ClubTime.Today( time );
	public IReadOnlyList<Site> Sites { get; private set; } = [];
	public IReadOnlyList<BookingAudit> Rows { get; private set; } = [];
	public int Total { get; private set; }
	public int Pages => Math.Max( 1, (int)Math.Ceiling( Total / (double)PageSize ) );
	public ListPaging Paging => new( PageNumber, Pages, PageNumber > 1 ? PageUrl( PageNumber - 1 ) : null, PageNumber < Pages ? PageUrl( PageNumber + 1 ) : null );
	public string ListUrl => Url.Page( "/Admin/Reports/BookingAudit", new { site = AdminSite.Club } )!;

	public async Task<IActionResult> OnGetAsync()
	{
		if ( !ModelState.IsValid || PageNumber < 1 ) return BadRequest();
		Sites = await db.Sites.AsNoTracking().OrderBy( s => s.Id ).ToListAsync();

		IQueryable<BookingAudit> rows;
		if ( BookingId is { } bookingId ) rows = BookingAuditReport.Trail( db, bookingId );
		else
		{
			BookingAuditAction? action = null;
			if ( !string.IsNullOrEmpty( ActionName ) )
			{
				if ( !Enum.TryParse<BookingAuditAction>( ActionName, out var parsed ) || !Enum.IsDefined( parsed ) ) return BadRequest();
				action = parsed;
			}
			int? siteId = null;
			if ( !string.IsNullOrEmpty( Location ) )
			{
				if ( Sites.FirstOrDefault( s => s.Code == Location ) is not { } site ) return BadRequest();
				siteId = site.Id;
			}
			if ( ThroughDate < FromDate ) return BadRequest();

			Who = FormValues.Text( Who );
			rows = BookingAuditReport.Query( db, new BookingAuditReport.Filter( siteId, FromDate, ThroughDate, action, Who, Lowered ) );
		}

		Total = await rows.CountAsync();
		if ( PageNumber > Pages ) return LocalRedirect( PageUrl( Pages ) );
		Rows = await rows.Skip( ( PageNumber - 1 ) * PageSize ).Take( PageSize ).ToListAsync();

		return Page();
	}

	public string SiteName( int siteId ) => Sites.FirstOrDefault( s => s.Id == siteId )?.Name ?? "";

	public string TrailUrl( int bookingId ) => Url.Page( "/Admin/Reports/BookingAudit", new { site = AdminSite.Club, booking = bookingId } )!;

	private string PageUrl( int page ) => BookingId is { } bookingId
		? Url.Page( "/Admin/Reports/BookingAudit", new { site = AdminSite.Club, booking = bookingId, p = page == 1 ? (int?)null : page } )!
		: Url.Page( "/Admin/Reports/BookingAudit", new
		{
			site = AdminSite.Club,
			location = string.IsNullOrEmpty( Location ) ? null : Location,
			from = FromDate.ToString( "yyyy-MM-dd" ),
			through = ThroughDate.ToString( "yyyy-MM-dd" ),
			action = string.IsNullOrEmpty( ActionName ) ? null : ActionName,
			who = string.IsNullOrEmpty( Who ) ? null : Who,
			lowered = Lowered ? true : (bool?)null,
			p = page == 1 ? (int?)null : page
		} )!;
}
