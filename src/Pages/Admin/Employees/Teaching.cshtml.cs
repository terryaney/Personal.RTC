using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Rtc.Web.Pages.Account;

namespace Rtc.Web.Pages.Admin.Employees;

/// <summary>The signed-in person's own teaching, and the Classes Taught dialog's requests.</summary>
public sealed class TeachingModel( RtcDbContext db, TimeProvider time, IOptionsMonitor<RtcOptions> options ) : PageModel
{
	public const string PageName = "/Admin/Employees/Teaching";
	public const string Title = "Teaching Hours";
	public const int PageSize = 25;

	[BindProperty( SupportsGet = true, Name = "p" )]
	public int PageNumber { get; set; } = 1;

	public IReadOnlyList<TeachingEntry> Entries { get; private set; } = [];
	public int Total { get; private set; }
	public DateOnly Today { get; private set; }
	public int Pages => Math.Max( 1, (int)Math.Ceiling( Total / (double)PageSize ) );
	public ListPaging Paging => new( PageNumber, Pages, PageNumber > 1 ? PageUrl( PageNumber - 1 ) : null, PageNumber < Pages ? PageUrl( PageNumber + 1 ) : null );

	private StaffLog.Person Person => StaffLog.Person.From( User );

	public async Task<IActionResult> OnGetAsync()
	{
		if ( !ModelState.IsValid || PageNumber < 1 ) return BadRequest();

		var email = Person.Email;
		var mine = db.TeachingEntries.AsNoTracking().Where( t => t.StaffEmail == email && t.Kind != TeachingKind.Private );
		Total = await mine.CountAsync();
		if ( PageNumber > Pages ) return LocalRedirect( PageUrl( Pages ) );

		Today = ClubTime.Today( time );
		Entries = await mine.OrderByDescending( t => t.Date ).ThenByDescending( t => t.Start ).ThenByDescending( t => t.Id ).Skip( ( PageNumber - 1 ) * PageSize ).Take( PageSize ).ToListAsync();
		return Page();
	}

	public async Task<IActionResult> OnGetClassesAsync( DateOnly? date )
	{
		if ( !ModelState.IsValid || date is not { } day ) return BadRequest();

		var slug = StaffPrincipal.Find( options.CurrentValue, Person.Email )?.Pro?.Trim();
		var instructor = string.IsNullOrEmpty( slug ) ? null : await db.Pros.AsNoTracking().Where( p => p.Slug == slug ).Select( p => p.Name ).SingleOrDefaultAsync();
		return new JsonResult( await TeachingLog.ClassesAsync( db, Person, day, instructor, ClubTime.Now( time ) ) );
	}

	/// <param name="notice">The page reloads and shows the result itself, in place of the dialog.</param>
	/// <returns>What was recorded; 400 with every problem.</returns>
	public async Task<IActionResult> OnPostRecordAsync( bool notice, [FromBody] TeachingLog.PicksInput? input )
	{
		if ( input is null ) return BadRequest();

		var (saved, problems) = await TeachingLog.RecordAsync( db, Person, input, ClubTime.Now( time ) );
		if ( saved is null ) return BadRequest( problems );

		if ( notice ) TempData[ "Message" ] = saved.Text;
		return new JsonResult( saved );
	}

	/// <returns>204 once saved; 400 with every problem.</returns>
	public async Task<IActionResult> OnPostSaveAsync( int? id, [FromBody] TeachingLog.RowInput? input )
	{
		if ( input is null ) return BadRequest();

		var entry = id is null ? null : await FindAsync( id.Value );
		if ( id is not null && entry is null ) return NotFound();

		var problems = await TeachingLog.SaveRowAsync( db, Person, entry, input, ClubTime.Now( time ) );
		if ( problems.Count > 0 ) return BadRequest( problems );

		TempData[ "Message" ] = id is null ? "Teaching added." : "Teaching saved.";
		return new NoContentResult();
	}

	public async Task<IActionResult> OnPostDeleteAsync( int id )
	{
		if ( await FindAsync( id ) is not { } entry ) return NotFound();

		if ( await StaffLog.DeleteAsync( db, entry ) ) TempData[ "Message" ] = "Teaching deleted.";
		else TempData[ "Error" ] = TeachingLog.Processed;

		return LocalRedirect( PageUrl( Math.Max( 1, PageNumber ) ) );
	}

	private Task<TeachingEntry?> FindAsync( int id )
	{
		var email = Person.Email;
		return db.TeachingEntries.SingleOrDefaultAsync( t => t.Id == id && t.StaffEmail == email && t.Kind != TeachingKind.Private );
	}

	/// <summary>The row's values as the editor's fields take them.</summary>
	public static string Values( TeachingEntry entry ) => JsonSerializer.Serialize( new Dictionary<string, string>
	{
		[ "date" ] = $"{entry.Date:yyyy-MM-dd}",
		[ "start" ] = SiteHours.Clock( entry.Start ),
		[ "minutes" ] = entry.Minutes.ToString( CultureInfo.InvariantCulture ),
		[ "note" ] = entry.Note ?? ""
	} );

	public RowMenu Menu( TeachingEntry entry )
	{
		var name = $"{TeachingLog.Title( entry )} on {entry.Date:ddd, MMM d}, {SiteHours.Clock( entry.Start )}";
		var delete = Url.Page( PageName, "Delete", new { id = entry.Id, p = PageNumber == 1 ? (int?)null : PageNumber } )!;
		return new RowMenu( name, "#edit",
			Links: entry.Note is null ? [ new( "Add Note", "#note", "admin-i-notes" ) ] : null,
			Actions: [ new( "Delete", delete, "rtc-i-trash", $"Delete {name}{( entry.Note is null ? "" : ", and its note" )}? This can't be undone.", "Delete This Teaching?", "Delete", Danger: true ) ] );
	}

	private string PageUrl( int page ) => Url.Page( PageName, new { p = page == 1 ? (int?)null : page } )!;
}
