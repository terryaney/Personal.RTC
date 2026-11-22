using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.History;

namespace Rtc.Web.Pages.Admin.WhatsNew;

public sealed class IndexModel( RtcDbContext db, TimeProvider time ) : PageModel
{
	public const string Title = "What's New";

	/// <param name="Name">"{event title} · {event date}" for an event update.</param>
	/// <param name="LastChangedAt">Null when no one has saved it since the import.</param>
	public sealed record UpdateRow( int Id, string Name, string? Label, bool IsEvent, Visibility Visibility, bool IsFeatured, bool ShowAsBanner, DateTime? LastChangedAt, string? LastChangedBy );

	public IReadOnlyList<UpdateRow> Updates { get; private set; } = [];

	/// <summary>An event hasn't ended, so Promote Event has something to offer.</summary>
	public bool CanPromote { get; private set; }

	/// <summary>An update that hasn't ended is in the home page banner.</summary>
	public bool HasBanner { get; private set; }

	/// <summary>An update that hasn't ended is featured in What's New.</summary>
	public bool HasFeature { get; private set; }

	/// <summary>The public What's New section as it shows today.</summary>
	public UpdatePreview Section { get; private set; } = null!;

	public async Task OnGetAsync()
	{
		var today = ClubTime.Today( time );
		var updates = await Listed()
			.AsNoTracking()
			.Include( u => u.EventOccurrence ).ThenInclude( o => o!.Event )
			.OrderBy( u => u.Sort ).ThenBy( u => u.Id )
			.Select( u => new
			{
				Update = u,
				Last = db.ContentHistory
					.Where( h => h.TableName == nameof( Update ) && h.RowId == u.Id )
					.OrderByDescending( h => h.ChangedAt )
					.Select( h => new { h.ChangedAt, h.ChangedBy } )
					.FirstOrDefault()
			} )
			.ToListAsync();

		Updates =
		[
			.. updates.Select( r => new UpdateRow(
				r.Update.Id,
				UpdateLinks.Name( r.Update ),
				r.Update.EventOccurrence is null ? r.Update.Label : null,
				r.Update.EventOccurrenceId is not null,
				Visibility.For( r.Update.ShowFrom, r.Update.ShowUntil, today ),
				r.Update.IsFeatured,
				r.Update.ShowAsBanner,
				r.Last?.ChangedAt,
				r.Last?.ChangedBy
			) )
		];

		var current = updates.Select( r => r.Update ).Where( u => u.ShowUntil is null || u.ShowUntil >= today ).ToList();
		HasBanner = current.Any( u => u.ShowAsBanner );
		HasFeature = current.Any( u => u.IsFeatured );
		CanPromote = await EventModel.Promotable( db, today ).AnyAsync();
		Section = await LiveSectionAsync( today );
	}

	public async Task<IActionResult> OnGetWhatsNewAsync() =>
		Partial( "_WhatsNewLive", await LiveSectionAsync( ClubTime.Today( time ) ) );

	private async Task<UpdatePreview> LiveSectionAsync( DateOnly today )
	{
		var values = DataValues.ByName( await DataValues.LoadAsync( db ) );
		return new( await WhatsNewBuilder.BuildAsync( db, today, values, preview: true, Request.PathBase ), null );
	}

	public async Task<IActionResult> OnPostSortAsync( [FromBody] int[] ids )
	{
		var updates = await Listed().ToListAsync();

		if ( !RowOrder.Apply( updates, ids, u => u.Id, ( u, sort ) => u.Sort = sort ) )
		{
			TempData[ "Error" ] = RowOrder.StaleMessage;
			return new ConflictResult();
		}

		await db.SaveChangesAsync();

		return new NoContentResult();
	}

	public async Task<IActionResult> OnPostDeleteAsync( int id )
	{
		var update = await Listed().Include( u => u.EventOccurrence ).ThenInclude( o => o!.Event ).SingleOrDefaultAsync( u => u.Id == id );

		if ( update is null ) return NotFound();

		var name = UpdateLinks.Name( update );
		update.IsDeleted = true;
		ContentHistoryWriter.AddChanges( db, update, Title, update.Title, User.FindFirstValue( ClaimTypes.Email )!, ClubTime.Now( time ), HistoryAction.Deleted );
		await db.SaveChangesAsync();

		TempData[ "Message" ] = $"Removed {( update.EventOccurrenceId is null ? name : $"the promotion for {name}" )}. View History can restore it.";

		return RedirectToPage();
	}

	private IQueryable<Update> Listed() => db.Updates.Where( u => !u.IsDeleted );
}
