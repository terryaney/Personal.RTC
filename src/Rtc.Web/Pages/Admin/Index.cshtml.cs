using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Data;
using Rtc.Web.Infrastructure;

namespace Rtc.Web.Pages.Admin;

public sealed class IndexModel( RtcDbContext db, TimeProvider time ) : PageModel
{
	/// <summary>A site row; <paramref name="LastChangedAt"/> is null when no one has saved it since the import.</summary>
	public sealed record SiteRow( string Code, string Name, DateTime? LastChangedAt, string? LastChangedBy );

	public DateOnly Today { get; private set; }

	public IReadOnlyList<SiteRow> Sites { get; private set; } = [];

	public IReadOnlyList<Update> LiveNow { get; private set; } = [];

	public IReadOnlyList<Update> EndingThisWeek { get; private set; } = [];

	public IReadOnlyList<Update> Scheduled { get; private set; } = [];

	public async Task OnGetAsync()
	{
		Today = ClubTime.Today( time );
		var weekEnd = Today.AddDays( 7 );

		Sites = await db.Sites.AsNoTracking()
			.OrderBy( s => s.Id )
			.Select( s => new
			{
				s.Code,
				s.Name,
				Last = db.ContentHistory
					.Where( h => h.SiteId == s.Id )

					.OrderByDescending( h => h.ChangedAt )
					.Select( h => new { h.ChangedAt, h.ChangedBy } )
					.FirstOrDefault()
			} )
			.Select( s => new SiteRow( s.Code, s.Name, s.Last == null ? null : s.Last.ChangedAt, s.Last == null ? null : s.Last.ChangedBy ) )
			.ToListAsync();

		var updates = await db.Updates.AsNoTracking()
			.Where( u => u.ShowUntil == null || u.ShowUntil >= Today )
			.OrderBy( u => u.Sort )
			.ToListAsync();

		LiveNow = [ .. updates.Where( u => u.ShowFrom == null || u.ShowFrom <= Today ) ];
		EndingThisWeek = [ .. LiveNow.Where( u => u.ShowUntil <= weekEnd ).OrderBy( u => u.ShowUntil ) ];
		Scheduled = [ .. updates.Where( u => u.ShowFrom > Today ).OrderBy( u => u.ShowFrom ) ];
	}
}
