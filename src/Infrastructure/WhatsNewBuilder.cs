using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Infrastructure;

/// <summary>The home page's What's New section: the live updates in sort order, led by the featured one. <c>_WhatsNew</c> renders it.</summary>
public static class WhatsNewBuilder
{
	/// <param name="Html">The update's rendered text; empty when it has none.</param>
	/// <param name="Figure">Set only on the lead card.</param>
	/// <param name="Event">Set for an update that promotes an event.</param>
	/// <param name="ImageUrl">The update's picture, under <c>/media</c>; null when it has none.</param>
	public sealed record Card( string Title, string? Label, string Html, string? Figure, string? FigureNote, EventDetails? Event, string? ImageUrl );

	/// <param name="Month">The date block's month, e.g. "June" or "Jun–Jul".</param>
	/// <param name="Days">The date block's days, e.g. "19–21".</param>
	/// <param name="Html">The event's rendered text.</param>
	public sealed record EventDetails( string Month, string Days, string? Who, string? Where, string? Cost, DateOnly? EntryDeadline, string? EntryFormUrl, string Html );

	public sealed record Section( Card? Lead, IReadOnlyList<Card> Others )
	{
		public bool IsEmpty => Lead is null && Others.Count == 0;
	}

	public static bool IsLive( DateOnly? from, DateOnly? until, DateOnly today ) =>
		( from is null || from <= today ) && ( until is null || until >= today );

	/// <param name="editing">The update being edited, as its form reads, with its <see cref="Update.Event"/> loaded: it shows in its sort position even when it isn't live today.</param>
	/// <param name="preview">Marks staff text problems, as the editor's preview does.</param>
	public static async Task<Section> BuildAsync( RtcDbContext db, DateOnly today, IReadOnlyDictionary<string, string?> values, bool preview, string pathBase, Update? editing = null )
	{
		var updates = await db.Updates.AsNoTracking()
			.Include( u => u.Event ).ThenInclude( e => e!.Site )
			.Include( u => u.Event ).ThenInclude( e => e!.EntryFormDocument )
			.Where( u => !u.IsDeleted && ( u.ShowFrom == null || u.ShowFrom <= today ) && ( u.ShowUntil == null || u.ShowUntil >= today ) )
			.ToListAsync();

		if ( editing is not null )
		{
			updates.RemoveAll( u => u.Id == editing.Id );
			updates.Add( editing );
		}

		var ordered = updates.OrderBy( u => u.Sort ).ThenBy( u => u.Id == 0 ? int.MaxValue : u.Id ).ToList();
		var lead = editing is { IsFeatured: true } ? editing : ordered.FirstOrDefault( u => u.IsFeatured && u != editing );

		Card ToCard( Update update, bool isLead ) => new(
			update.Event?.Title ?? update.Title,
			update.Label,
			StaffText.Render( update.Body, values, preview, pathBase ).Html,
			isLead ? update.FeatureFigure : null,
			isLead ? update.FeatureFigureNote : null,
			update.Event is { } linked ? Details( linked, values, preview, pathBase ) : null,
			update.ImagePath is { } image ? $"{pathBase}/{image}" : null
		);

		return new( lead is null ? null : ToCard( lead, true ), [ .. ordered.Where( u => u != lead ).Select( u => ToCard( u, false ) ) ] );
	}

	private static EventDetails Details( Event linked, IReadOnlyDictionary<string, string?> values, bool preview, string pathBase )
	{
		var first = linked.FirstDate;
		var last = linked.LastDate ?? first;
		var ( month, days ) = first is not { } start || last is not { } end ? ( "", "" )
			: start == end ? ( $"{start:MMMM}", $"{start.Day}" )
			: start.Month == end.Month && start.Year == end.Year ? ( $"{start:MMMM}", $"{start.Day}–{end.Day}" )
			: ( $"{start:MMM}–{end:MMM}", $"{start.Day}–{end.Day}" );

		return new(
			month,
			days,
			linked.Who,
			linked.Site?.Name ?? linked.LocationText,
			linked.CostText,
			linked.EntryDeadline,
			linked.EntryFormDocument is { } form ? $"{pathBase}/{form.FilePath}" : null,
			StaffText.Render( linked.Body, values, preview, pathBase ).Html
		);
	}
}
