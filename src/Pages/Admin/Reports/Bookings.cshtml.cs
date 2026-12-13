using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Rtc.Web.Pages.Account;

namespace Rtc.Web.Pages.Admin.Reports;

public sealed class BookingsModel( RtcDbContext db, TimeProvider time, IOptions<RtcOptions> options ) : PageModel
{
	public DateOnly Today => ClubTime.Today( time );

	public async Task<IActionResult> OnGetCsvAsync( string location, string period, DateOnly? date, CancellationToken cancellationToken )
	{
		if ( !ModelState.IsValid || location is not ("indoor" or "outdoor") ) return BadRequest();
		var today = Today;
		var monday = today.AddDays( -( ( (int)today.DayOfWeek + 6 ) % 7 ) );
		var month = new DateOnly( today.Year, today.Month, 1 );
		(DateOnly First, DateOnly Last)? range = period switch
		{
			"day" => ( date ?? today, date ?? today ),
			"week" => ( monday, monday.AddDays( 6 ) ),
			"last-week" => ( monday.AddDays( -7 ), monday.AddDays( -1 ) ),
			"month" => ( month, month.AddMonths( 1 ).AddDays( -1 ) ),
			"last-month" => ( month.AddMonths( -1 ), month.AddDays( -1 ) ),
			_ => null
		};
		if ( range is not { } dates ) return BadRequest();
		var site = await db.Sites.AsNoTracking().SingleOrDefaultAsync( s => s.Code == location, cancellationToken );
		if ( site is null ) return NotFound();
		return new CsvFileResult<string?[]>( BookingsCsv.Rows( db, site, dates.First, dates.Last, by => by == "import" ? "Import" : StaffPrincipal.Find( options.Value, by )?.Name ?? by ),
			$"bookings-{location}-{dates.First:yyyy-MM-dd}-{dates.Last:yyyy-MM-dd}.csv", BookingsCsv.Columns, row => row );
	}
}
