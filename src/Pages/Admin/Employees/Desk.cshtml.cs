using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Admin.Employees;

/// <summary>The signed-in person's own desk shifts, and the Start and End Desk Shift dialog's requests.</summary>
public sealed class DeskModel( RtcDbContext db, TimeProvider time ) : PageModel
{
	public const string PageName = "/Admin/Employees/Desk";
	public const string Title = "Desk Hours";
	public const int PageSize = 25;

	[BindProperty( SupportsGet = true, Name = "p" )]
	public int PageNumber { get; set; } = 1;

	public IReadOnlyList<DeskShift> Shifts { get; private set; } = [];
	public int Total { get; private set; }
	public DateOnly Today { get; private set; }
	public bool HasOpen { get; private set; }
	public int Pages => Math.Max( 1, (int)Math.Ceiling( Total / (double)PageSize ) );
	public ListPaging Paging => new( PageNumber, Pages, PageNumber > 1 ? PageUrl( PageNumber - 1 ) : null, PageNumber < Pages ? PageUrl( PageNumber + 1 ) : null );

	private StaffLog.Person Person => StaffLog.Person.From( User );

	public async Task<IActionResult> OnGetAsync()
	{
		if ( !ModelState.IsValid || PageNumber < 1 ) return BadRequest();

		var email = Person.Email;
		var mine = db.DeskShifts.AsNoTracking().Where( d => d.StaffEmail == email );
		Total = await mine.CountAsync();
		if ( PageNumber > Pages ) return LocalRedirect( PageUrl( Pages ) );

		Today = ClubTime.Today( time );
		HasOpen = await mine.AnyAsync( d => d.TimeOut == null );
		Shifts = await mine.OrderByDescending( d => d.Date ).ThenByDescending( d => d.TimeIn ).Skip( ( PageNumber - 1 ) * PageSize ).Take( PageSize ).ToListAsync();
		return Page();
	}

	/// <returns>204 once saved; 400 with every problem.</returns>
	public async Task<IActionResult> OnPostSaveAsync( int? id, [FromBody] DeskLog.RowInput? input )
	{
		if ( input is null ) return BadRequest();

		var shift = id is null ? null : await FindAsync( id.Value );
		if ( id is not null && shift is null ) return NotFound();

		var problems = await DeskLog.SaveRowAsync( db, Person, shift, input, ClubTime.Now( time ) );
		if ( problems.Count > 0 ) return BadRequest( problems );

		TempData[ "Message" ] = id is null ? "Shift added." : "Shift saved.";
		return new NoContentResult();
	}

	public async Task<IActionResult> OnPostDeleteAsync( int id )
	{
		if ( await FindAsync( id ) is not { } shift ) return NotFound();

		if ( await StaffLog.DeleteAsync( db, shift ) ) TempData[ "Message" ] = "Shift deleted.";
		else TempData[ "Error" ] = DeskLog.Processed;

		return LocalRedirect( PageUrl( Math.Max( 1, PageNumber ) ) );
	}

	public async Task<IActionResult> OnGetShiftAsync() => new JsonResult( await DeskLog.DialogAsync( db, Person, ClubTime.Now( time ) ) );

	public async Task<IActionResult> OnPostStartAsync( bool notice, [FromBody] DeskLog.ShiftInput? input ) =>
		input is null ? BadRequest() : Answer( await DeskLog.StartAsync( db, Person, input, ClubTime.Now( time ) ), notice );

	public async Task<IActionResult> OnPostEndAsync( bool notice, [FromBody] DeskLog.ShiftInput? input ) =>
		input is null ? BadRequest() : Answer( await DeskLog.EndAsync( db, Person, input, ClubTime.Now( time ) ), notice );

	/// <param name="notice">The page reloads and shows the result itself, in place of the dialog.</param>
	private IActionResult Answer( (DeskLog.Saved? Saved, IReadOnlyList<LogProblem> Problems) result, bool notice )
	{
		if ( result.Saved is not { } saved ) return BadRequest( result.Problems );

		if ( notice ) TempData[ "Message" ] = $"{saved.Title}. {saved.Text}";
		return new JsonResult( saved );
	}

	private Task<DeskShift?> FindAsync( int id )
	{
		var email = Person.Email;
		return db.DeskShifts.SingleOrDefaultAsync( d => d.Id == id && d.StaffEmail == email );
	}

	/// <summary>The row's values as the editor's fields take them.</summary>
	public static string Values( DeskShift shift ) => JsonSerializer.Serialize( new Dictionary<string, string>
	{
		[ "date" ] = $"{shift.Date:yyyy-MM-dd}",
		[ "in" ] = SiteHours.Clock( shift.TimeIn ),
		[ "out" ] = shift.TimeOut is { } to ? SiteHours.Clock( to ) : ""
	} );

	public RowMenu Menu( DeskShift shift )
	{
		var times = shift.TimeOut is { } to ? $"{SiteHours.Clock( shift.TimeIn )}-{SiteHours.Clock( to )}" : $"started at {SiteHours.Clock( shift.TimeIn )}";
		var name = $"{shift.Date:ddd, MMM d}, {times}";
		var delete = Url.Page( PageName, "Delete", new { id = shift.Id, p = PageNumber == 1 ? (int?)null : PageNumber } )!;
		return new RowMenu( name, "#edit", Actions: [ new( "Delete", delete, "rtc-i-trash", $"Delete the shift on {name}? This can't be undone.", "Delete This Shift?", "Delete", Danger: true ) ] );
	}

	private string PageUrl( int page ) => Url.Page( PageName, new { p = page == 1 ? (int?)null : page } )!;
}