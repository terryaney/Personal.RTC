using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Admin.Events;

public sealed class IndexModel( RtcDbContext db, TimeProvider time ) : PageModel
{
	public const string Title = "Events";

	/// <param name="When">The shown occurrence's dates, e.g. "Jun 19–21, 2026": the next one, or the last once all have ended; empty with none.</param>
	/// <param name="Occurrences">How many occurrences a recurring event has.</param>
	/// <param name="LastChangedAt">The latest save to the event or any of its occurrences; null when no one has saved them since the import.</param>
	public sealed record EventRow( int Id, string Title, bool IsRecurring, string When, int Occurrences, string? Where, bool HasEnded, DateTime? LastChangedAt, string? LastChangedBy );

	/// <summary>Upcoming events first, soonest first; then ended events, latest first.</summary>
	public IReadOnlyList<EventRow> Events { get; private set; } = [];

	public async Task OnGetAsync()
	{
		var today = ClubTime.Today( time );
		var events = await db.Events.AsNoTracking()
			.Select( e => new
			{
				e.Id,
				e.Title,
				e.IsRecurring,
				Where = e.Site != null ? e.Site.Name : e.LocationText,
				Occurrences = e.Occurrences.Select( o => new { o.Id, o.FirstDate, o.LastDate } ).ToList()
			} )
			.ToListAsync();

		var saves = await db.ContentHistory.AsNoTracking()
			.Where( h => h.TableName == nameof( Event ) || h.TableName == nameof( EventOccurrence ) )
			.Select( h => new { h.TableName, h.RowId, h.ChangedAt, h.ChangedBy } )
			.ToListAsync();

		var rows = events.Select( e =>
		{
			var next = e.Occurrences
				.Where( o => !EventDates.HasEnded( o.FirstDate, o.LastDate, today ) )
				.OrderBy( o => o.FirstDate?.DayNumber ?? int.MaxValue )
				.FirstOrDefault();
			var shown = next ?? e.Occurrences.OrderByDescending( o => o.FirstDate?.DayNumber ?? 0 ).FirstOrDefault();
			var last = saves
				.Where( s => s.TableName == nameof( Event ) ? s.RowId == e.Id : e.Occurrences.Any( o => o.Id == s.RowId ) )
				.MaxBy( s => s.ChangedAt );

			return ( Row: new EventRow(
				e.Id, e.Title, e.IsRecurring, EventDates.Text( shown?.FirstDate, shown?.LastDate ), e.Occurrences.Count, e.Where,
				next is null && shown is not null, last?.ChangedAt, last?.ChangedBy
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
}
