using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.History;

namespace Rtc.Web.Pages.Admin.Pros;

public sealed class IndexModel( RtcDbContext db, TimeProvider time, MediaLibrary media ) : PageModel
{
	public const string Title = "Pros";

	/// <param name="Photo">The photo's URL, its 600px copy when there is one; null with no photo.</param>
	/// <param name="LastChangedAt">The latest save to the pro; null when no one has saved it since the import.</param>
	public sealed record ProRow( int Id, string Name, string? Role, string? Photo, int? StartYear, string? Resides, bool Enabled, DateTime? LastChangedAt, string? LastChangedBy );

	public IReadOnlyList<ProRow> Pros { get; private set; } = [];

	public async Task OnGetAsync()
	{
		var pros = await Listed().AsNoTracking()
			.OrderBy( p => p.Sort ).ThenBy( p => p.Id )
			.Select( p => new
			{
				p.Id,
				p.Name,
				p.Role,
				p.PhotoPath,
				p.StartYear,
				p.Resides,
				p.Active,
				Last = db.ContentHistory
					.Where( h => h.TableName == nameof( Pro ) && h.RowId == p.Id )
					.OrderByDescending( h => h.ChangedAt )
					.Select( h => new { h.ChangedAt, h.ChangedBy } )
					.FirstOrDefault()
			} )
			.ToListAsync();

		var thumbs = ( await media.ImagesAsync() ).ToDictionary( i => i.Path, i => i.ThumbPath );

		Pros =
		[
			.. pros.Select( p => new ProRow(
				p.Id, p.Name, p.Role, p.PhotoPath is null ? null : Url.Content( $"~/{thumbs.GetValueOrDefault( p.PhotoPath, p.PhotoPath )}" ),
				p.StartYear, p.Resides, p.Active, p.Last?.ChangedAt, p.Last?.ChangedBy
			) )
		];
	}

	public async Task<IActionResult> OnPostSortAsync( [FromBody] int[] ids )
	{
		var pros = await Listed().ToListAsync();

		if ( !RowOrder.Apply( pros, ids, p => p.Id, ( p, sort ) => p.Sort = sort ) )
		{
			TempData[ "Error" ] = RowOrder.StaleMessage;
			return new ConflictResult();
		}

		await db.SaveChangesAsync();

		return new NoContentResult();
	}

	public async Task<IActionResult> OnPostEnabledAsync( int id )
	{
		if ( await Listed().SingleOrDefaultAsync( p => p.Id == id ) is not { } pro ) return NotFound();

		pro.Active = !pro.Active;
		ContentHistoryWriter.AddChanges( db, pro, Title, pro.Name, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ) );
		await db.SaveChangesAsync();

		TempData[ "Message" ] = pro.Active
			? $"{pro.Name} is enabled: shown on the public site."
			: $"{pro.Name} is disabled: hidden from the public site until enabled again.";

		return RedirectToPage( new { site = AdminSite.Club } );
	}

	public async Task<IActionResult> OnPostDeleteAsync( int id )
	{
		if ( await Listed().SingleOrDefaultAsync( p => p.Id == id ) is not { } pro ) return NotFound();

		pro.IsDeleted = true;
		ContentHistoryWriter.AddChanges( db, pro, Title, pro.Name, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ), HistoryAction.Deleted );
		await db.SaveChangesAsync();

		TempData[ "Message" ] = $"Deleted {pro.Name}. View History can restore it.";

		return RedirectToPage( new { site = AdminSite.Club } );
	}

	private IQueryable<Pro> Listed() => db.Pros.Where( p => !p.IsDeleted );
}
