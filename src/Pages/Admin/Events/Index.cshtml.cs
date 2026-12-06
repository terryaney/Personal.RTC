using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Admin.Events;

public sealed class IndexModel( RtcDbContext db, TimeProvider time ) : PageModel
{
	public const string Title = "Events";

	/// <param name="When">The shown occurrence's dates, e.g. "Jun 19-21, 2026": the next one, or the last once all have ended; empty with none.</param>
	/// <param name="Occurrences">How many occurrences a recurring event has.</param>
	/// <param name="Promotions">How many What's New promotions its occurrences have, removed with it.</param>
	public sealed record EventRow( int Id, string Title, bool IsRecurring, string When, int Occurrences, int Promotions, string? Where, bool HasEnded );

	/// <summary>Upcoming events first, soonest first; then ended events, latest first.</summary>
	public IReadOnlyList<EventRow> Events { get; private set; } = [];

	public async Task OnGetAsync()
	{
		var today = ClubTime.Today( time );
		var events = await Listed().AsNoTracking()
			.Select( e => new
			{
				e.Id,
				e.Title,
				e.IsRecurring,
				Where = e.Site != null ? e.Site.Name : e.LocationText,
				Occurrences = e.Occurrences.Select( o => new { o.Id, o.FirstDate, o.LastDate } ).ToList(),
				Promotions = EventPromotions.Listed( db ).Count( u => u.EventOccurrence!.EventId == e.Id )
			} )
			.ToListAsync();

		var rows = events.Select( e =>
		{
			var next = e.Occurrences
				.Where( o => !EventDates.HasEnded( o.FirstDate, o.LastDate, today ) )
				.OrderBy( o => o.FirstDate?.DayNumber ?? int.MaxValue )
				.FirstOrDefault();
			var shown = next ?? e.Occurrences.OrderByDescending( o => o.FirstDate?.DayNumber ?? 0 ).FirstOrDefault();
			return ( Row: new EventRow(
				e.Id, e.Title, e.IsRecurring, EventDates.Text( shown?.FirstDate, shown?.LastDate ), e.Occurrences.Count, e.Promotions, e.Where,
				next is null && shown is not null
			), Day: shown?.FirstDate?.DayNumber );
		} );

		Events =
		[
			.. rows
				.OrderBy( x => x.Row.HasEnded )
				.ThenBy( x => x.Row.HasEnded ? 0 : x.Day ?? int.MaxValue )
				.ThenByDescending( x => x.Row.HasEnded ? x.Day ?? 0 : 0 )
				.Select( x => x.Row )
		];
	}

	public async Task<IActionResult> OnPostDeleteAsync( int id )
	{
		var linked = await Listed().SingleOrDefaultAsync( e => e.Id == id );

		if ( linked is null ) return NotFound();

		linked.IsDeleted = true;
		var removed = await EventPromotions.RemoveAsync( db, EventPromotions.Listed( db ).Where( u => u.EventOccurrence!.EventId == id ) );
		await db.SaveChangesAsync();

		TempData[ "Message" ] = $"Deleted {linked.Title}{EventPromotions.Removed( removed )}.";

		return RedirectToPage();
	}

	/// <returns>The confirm text for deleting <paramref name="row"/>.</returns>
	public static string DeleteConfirm( EventRow row )
	{
		var occurrences = row.IsRecurring && row.Occurrences > 0
			? $" This also deletes its {( row.Occurrences == 1 ? "1 occurrence" : $"{row.Occurrences} occurrences" )}."
			: "";

		return $"{row.Title} will no longer be listed.{occurrences}{EventPromotions.Warning( row.Promotions )}";
	}

	private IQueryable<Event> Listed() => db.Events.Where( e => !e.IsDeleted );
}
