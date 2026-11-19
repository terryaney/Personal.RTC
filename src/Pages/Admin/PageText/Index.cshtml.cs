using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Admin.PageText;

public sealed class IndexModel( RtcDbContext db ) : PageModel
{
	public const string Title = "Page Text";

	/// <param name="LastChangedAt">Null when no one has saved the block since the import.</param>
	public sealed record BlockRow( int Id, string Title, string ShownOn, bool IsEmpty, DateTime? LastChangedAt, string? LastChangedBy );

	public string SiteCode { get; private set; } = "";

	public IReadOnlyList<BlockRow> Blocks { get; private set; } = [];

	public async Task<IActionResult> OnGetAsync()
	{
		SiteCode = AdminSite.FromRoute( HttpContext )!;

		if ( !PageBlocks.ForSite( SiteCode ).Any() ) return NotFound();

		var rows = await db.PageTexts.AsNoTracking()
			.Where( t => t.Site!.Code == SiteCode )
			.Select( t => new
			{
				t.Id,
				t.Page,
				t.BlockKey,
				IsEmpty = t.Body == "",
				Last = db.ContentHistory
					.Where( h => h.TableName == nameof( Data.PageText ) && h.RowId == t.Id )
					.OrderByDescending( h => h.ChangedAt )
					.Select( h => new { h.ChangedAt, h.ChangedBy } )
					.FirstOrDefault()
			} )
			.ToListAsync();

		Blocks =
		[
			.. PageBlocks.ForSite( SiteCode ).Join( rows, b => ( b.Page, b.Key ), r => ( r.Page, r.BlockKey ),
				( b, r ) => new BlockRow( r.Id, b.Title, b.ShownOn, r.IsEmpty, r.Last?.ChangedAt, r.Last?.ChangedBy )
			)
		];

		return Page();
	}
}
