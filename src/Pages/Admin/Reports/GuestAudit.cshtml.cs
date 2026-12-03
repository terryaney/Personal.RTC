using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;

namespace Rtc.Web.Pages.Admin.Reports;

public sealed class GuestAuditModel( RtcDbContext db, TimeProvider time ) : PageModel
{
	public const string Title = "Guest Audit";
	public const int PageSize = 25;

	[BindProperty( SupportsGet = true, Name = "view" )]
	public string? View { get; set; }
	public string SelectedView => View ?? "7";
	[BindProperty( SupportsGet = true, Name = "q" )]
	public string? Query { get; set; }
	[BindProperty( SupportsGet = true, Name = "p" )]
	public int PageNumber { get; set; } = 1;
	public IReadOnlyList<GuestAudit.Row> Rows { get; private set; } = [];
	public IReadOnlyList<int> MergeableIds { get; private set; } = [];
	public int Total { get; private set; }
	public int Pages => Math.Max( 1, (int)Math.Ceiling( Total / (double)PageSize ) );
	public ListFilter Filter => new( "Guests to View", SelectedView, [ ( "7", "Last 7 Days" ), ( "30", "Last 30 Days" ), ( "all", "All Guests" ) ], Query, PageUrl( 1, false ) );
	public ListPaging Paging => new( PageNumber, Pages, PageNumber > 1 ? PageUrl( PageNumber - 1 ) : null, PageNumber < Pages ? PageUrl( PageNumber + 1 ) : null );
	public string DownloadUrl => Url.Page( "/Admin/Reports/GuestAudit", "Csv", new { site = AdminSite.Club, view = SelectedView, q = Query } )!;
	public string ReturnUrl => PageUrl( PageNumber );

	public async Task<IActionResult> OnGetAsync()
	{
		if ( !Valid() || PageNumber < 1 ) return BadRequest();
		Query = FormValues.Text( Query );
		var rows = GuestAudit.Query( db, ClubTime.Now( time ), SelectedView, Query );
		Total = await rows.CountAsync();
		if ( PageNumber > Pages ) return LocalRedirect( PageUrl( Pages ) );
		Rows = await rows.Skip( ( PageNumber - 1 ) * PageSize ).Take( PageSize ).ToListAsync();
		if ( PresentationSettings.MergeSupport( HttpContext ) )
		{
			var ids = Rows.Select( r => r.MemberId ).ToList();
			MergeableIds = await Members.MergeModel.Guests( db.Members ).Where( m => ids.Contains( m.Id ) ).Select( m => m.Id ).ToListAsync();
		}
		return Page();
	}

	public IActionResult OnGetCsv()
	{
		if ( !Valid() ) return BadRequest();
		var now = ClubTime.Now( time );
		return new CsvFileResult<GuestAudit.Row>(
			GuestAudit.Query( db, now, SelectedView, FormValues.Text( Query ) ), $"guest-audit-{now:yyyy-MM-dd}.csv",
			[ "Member ID", "First Name", "Last Name", "Email", "Phone", "Last Visit", "Visits", "Fees Waived", "Guest Fees", "Paid", "Unpaid" ],
			row => [
				row.MemberId.ToString( CultureInfo.InvariantCulture ), row.FirstName, row.LastName, row.Email, row.Phone,
				row.LastVisit.ToString( "yyyy-MM-dd", CultureInfo.InvariantCulture ), row.Visits.ToString( CultureInfo.InvariantCulture ), row.Waived.ToString( CultureInfo.InvariantCulture ),
				( row.FeesCents / 100m ).ToString( "0.00", CultureInfo.InvariantCulture ), ( row.PaidCents / 100m ).ToString( "0.00", CultureInfo.InvariantCulture ), ( row.UnpaidCents / 100m ).ToString( "0.00", CultureInfo.InvariantCulture )
			]
		);
	}

	private bool Valid() => ModelState.IsValid && SelectedView is "7" or "30" or "all";
	private string PageUrl( int page, bool query = true ) => Url.Page( "/Admin/Reports/GuestAudit", new { site = AdminSite.Club, view = SelectedView, q = query ? Query : null, p = page == 1 ? (int?)null : page } )!;

}
