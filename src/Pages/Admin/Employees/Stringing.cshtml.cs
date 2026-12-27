using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Courts;

namespace Rtc.Web.Pages.Admin.Employees;

/// <summary>The signed-in person's own racquets strung, and the Strung a Racquet dialog's requests.</summary>
public sealed class StringingModel( RtcDbContext db, TimeProvider time ) : PageModel
{
	public const string PageName = "/Admin/Employees/Stringing";
	public const string Title = "Racquets Strung";
	public const int PageSize = 25;

	/// <summary>A player in the picker's search.</summary>
	/// <param name="Note">The member's email; null for none.</param>
	public sealed record Player( string Value, string Text, string? Note, string? Chip, string? ChipTone );

	/// <param name="Date">"Monday, December 21", the day Strung a Racquet logs.</param>
	public sealed record Dialog( string Date, IReadOnlyList<string> Strings );

	[BindProperty( SupportsGet = true, Name = "p" )]
	public int PageNumber { get; set; } = 1;

	public IReadOnlyList<StringingEntry> Entries { get; private set; } = [];
	public IReadOnlyList<string> Strings { get; private set; } = [];
	public int Total { get; private set; }
	public DateOnly Today { get; private set; }
	public int Pages => Math.Max( 1, (int)Math.Ceiling( Total / (double)PageSize ) );
	public ListPaging Paging => new( PageNumber, Pages, PageNumber > 1 ? PageUrl( PageNumber - 1 ) : null, PageNumber < Pages ? PageUrl( PageNumber + 1 ) : null );

	private StaffLog.Person Person => StaffLog.Person.From( User );

	public async Task<IActionResult> OnGetAsync()
	{
		if ( !ModelState.IsValid || PageNumber < 1 ) return BadRequest();

		var email = Person.Email;
		var mine = db.StringingEntries.AsNoTracking().Where( s => s.StaffEmail == email );
		Total = await mine.CountAsync();
		if ( PageNumber > Pages ) return LocalRedirect( PageUrl( Pages ) );

		Today = ClubTime.Today( time );
		Strings = await StringingLog.ShopStringsAsync( db );
		Entries = await mine.OrderByDescending( s => s.Date ).ThenByDescending( s => s.Id ).Skip( ( PageNumber - 1 ) * PageSize ).Take( PageSize ).ToListAsync();
		return Page();
	}

	/// <summary>The player picker's search, busiest first, for any sign-in that can log hours.</summary>
	/// <param name="plain">The public picker, which has no chips: a guest says so after the name.</param>
	public async Task<IActionResult> OnGetMembersAsync( string? q, bool plain )
	{
		var found = await BookingMembers.SearchAsync( db, q, ClubTime.Today( time ), null );
		return new JsonResult( found.Select( p => new Player( $"{StringingLog.MemberPrefix}{p.Id}", p.Guest && plain ? $"{p.Name} (guest)" : p.Name, p.Email,
			p.Guest && !plain ? "Guest" : null, p.Guest && !plain ? "neutral" : null ) ) );
	}

	public async Task<IActionResult> OnGetDialogAsync() =>
		new JsonResult( new Dialog( ClubTime.Today( time ).ToString( "dddd, MMMM d", CultureInfo.InvariantCulture ), await StringingLog.ShopStringsAsync( db ) ) );

	/// <returns>What was recorded; 400 with every problem.</returns>
	public async Task<IActionResult> OnPostRecordAsync( [FromBody] StringingLog.RowInput? input )
	{
		if ( input is null ) return BadRequest();

		var (saved, problems) = await StringingLog.RecordAsync( db, Person, input, ClubTime.Now( time ) );
		return saved is null ? BadRequest( problems ) : new JsonResult( saved );
	}

	/// <returns>204 once saved; 400 with every problem.</returns>
	public async Task<IActionResult> OnPostSaveAsync( int? id, [FromBody] StringingLog.RowInput? input )
	{
		if ( input is null ) return BadRequest();

		var entry = id is null ? null : await FindAsync( id.Value );
		if ( id is not null && entry is null ) return NotFound();

		var problems = await StringingLog.SaveRowAsync( db, Person, entry, input, ClubTime.Now( time ) );
		if ( problems.Count > 0 ) return BadRequest( problems );

		TempData[ "Message" ] = id is null ? "Racquet added." : "Racquet saved.";
		return new NoContentResult();
	}

	public async Task<IActionResult> OnPostDeleteAsync( int id )
	{
		if ( await FindAsync( id ) is not { } entry ) return NotFound();

		if ( await StaffLog.DeleteAsync( db, entry ) ) TempData[ "Message" ] = "Racquet deleted.";
		else TempData[ "Error" ] = StringingLog.Processed;

		return LocalRedirect( PageUrl( Math.Max( 1, PageNumber ) ) );
	}

	private Task<StringingEntry?> FindAsync( int id )
	{
		var email = Person.Email;
		return db.StringingEntries.SingleOrDefaultAsync( s => s.Id == id && s.StaffEmail == email );
	}

	/// <summary>The row's values as the editor's fields take them; playerText names a picked member's option.</summary>
	public static string Values( StringingEntry entry ) => JsonSerializer.Serialize( new Dictionary<string, string>
	{
		[ "date" ] = $"{entry.Date:yyyy-MM-dd}",
		[ "player" ] = entry.MemberId is { } id ? $"{StringingLog.MemberPrefix}{id}" : entry.PlayerName,
		[ "playerText" ] = entry.PlayerName,
		[ "racquet" ] = entry.Racquet,
		[ "string1" ] = entry.String1,
		[ "tension1" ] = StringingLog.Tension( entry.Tension1 ),
		[ "string2" ] = entry.String2 ?? "",
		[ "tension2" ] = entry.Tension2 is { } second ? StringingLog.Tension( second ) : "",
		[ "note" ] = entry.Note ?? ""
	} );

	public RowMenu Menu( StringingEntry entry )
	{
		var name = $"{entry.PlayerName} on {entry.Date:ddd, MMM d}";
		var delete = Url.Page( PageName, "Delete", new { id = entry.Id, p = PageNumber == 1 ? (int?)null : PageNumber } )!;
		return new RowMenu( name, "#edit",
			Actions: [ new( "Delete", delete, "rtc-i-trash", $"Delete {name}, {entry.Racquet}? This can't be undone.", "Delete This Racquet?", "Delete", Danger: true ) ] );
	}

	private string PageUrl( int page ) => Url.Page( PageName, new { p = page == 1 ? (int?)null : page } )!;
}
