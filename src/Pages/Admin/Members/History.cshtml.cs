using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Admin.Members;

public sealed class HistoryModel( RtcDbContext db ) : PageModel
{
	public sealed record Change( string Label, string? Before, string? After );
	public sealed record Edit( DateTime When, string Who, string Action, IReadOnlyList<Change> Changes );
	[BindProperty( SupportsGet = true )]
	public int Id { get; set; }
	[BindProperty( SupportsGet = true, Name = "p" )]
	public int PageNumber { get; set; } = 1;
	public string Name { get; private set; } = "";
	public IReadOnlyList<Edit> Edits { get; private set; } = [];
	public ListPaging Paging { get; private set; } = new( 1, 1, null, null );

	public async Task<IActionResult> OnGetAsync()
	{
		if ( !ModelState.IsValid || PageNumber < 1 ) return BadRequest();
		var member = await db.Members.AsNoTracking().SingleOrDefaultAsync( m => m.Id == Id );
		if ( member is null ) return NotFound();
		Name = $"{member.FirstName} {member.LastName}";
		var query = db.ContentHistory.AsNoTracking().Where( h => h.TableName == nameof( Member ) && h.RowId == Id );
		var pages = Math.Max( 1, (int)Math.Ceiling( await query.CountAsync() / 25d ) );
		if ( PageNumber > pages ) return NotFound();
		var rows = await query.OrderByDescending( h => h.ChangedAt ).ThenByDescending( h => h.Id ).Skip( ( PageNumber - 1 ) * 25 ).Take( 25 ).ToListAsync();
		Edits = [ .. rows.Select( h =>
		{
			var before = JsonSerializer.Deserialize<Dictionary<string, string?>>( h.BeforeJson )!;
			var after = JsonSerializer.Deserialize<Dictionary<string, string?>>( h.AfterJson )!;
			return new Edit( h.ChangedAt, h.ChangedBy, h.Action.ToString(), [ .. before.Keys.Union( after.Keys ).Select( k => new Change( k, before.GetValueOrDefault( k ), after.GetValueOrDefault( k ) ) ) ] );
		} ) ];
		string PageUrl( int p ) => Url.Page( "/Admin/Members/History", new { site = AdminSite.Club, id = Id, p } )!;
		Paging = new( PageNumber, pages, PageNumber > 1 ? PageUrl( PageNumber - 1 ) : null, PageNumber < pages ? PageUrl( PageNumber + 1 ) : null );
		return Page();
	}
}
