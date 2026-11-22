using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.History;

namespace Rtc.Web.Pages.Admin.Events;

/// <summary>The What's New promotions of an event's occurrences, removed when the event or occurrence is deleted.</summary>
public static class EventPromotions
{
	public static IQueryable<Update> Listed( RtcDbContext db ) => db.Updates.Where( u => !u.IsDeleted && u.EventOccurrenceId != null );

	/// <summary>Soft-deletes <paramref name="promotions"/>, each with its own History card on What's New; the caller saves.</summary>
	/// <returns>How many were removed.</returns>
	public static async Task<int> RemoveAsync( RtcDbContext db, IQueryable<Update> promotions, string changedBy, DateTime changedAt )
	{
		var removed = await promotions.ToListAsync();

		foreach ( var update in removed )
		{
			update.IsDeleted = true;
			ContentHistoryWriter.AddChanges( db, update, WhatsNew.IndexModel.Title, update.Title, changedBy, changedAt, HistoryAction.Deleted );
		}

		return removed.Count;
	}

	/// <returns>The confirm's sentence about removing <paramref name="count"/> promotions, with a leading space; empty with none.</returns>
	public static string Warning( int count ) => count switch
	{
		0 => "",
		1 => " Its What's New promotion is removed too; What's New's View History can restore it.",
		_ => $" Its {count} What's New promotions are removed too; What's New's View History can restore them."
	};

	/// <returns>" and removed its 2 What's New promotions", or empty with none.</returns>
	public static string Removed( int count ) => count switch
	{
		0 => "",
		1 => " and removed its What's New promotion",
		_ => $" and removed its {count} What's New promotions"
	};
}
