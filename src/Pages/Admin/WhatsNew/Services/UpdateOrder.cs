using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Admin.WhatsNew;

/// <summary>What's New order: updates that haven't expired by Sort, then expired ones by Show Until, newest first.</summary>
public static class UpdateOrder
{
	/// <summary>The top of the list, where a new or expired update goes.</summary>
	public const int First = 0;

	public static bool IsExpired( DateOnly? showUntil, DateOnly today ) => showUntil < today;

	/// <returns>The tracked updates that haven't expired, in order, with their events loaded for their names.</returns>
	public static Task<List<Update>> CurrentAsync( RtcDbContext db, DateOnly today ) =>
		db.Updates
			.Include( u => u.EventOccurrence ).ThenInclude( o => o!.Event )
			.Where( u => ( u.ShowUntil == null || u.ShowUntil >= today ) )
			.OrderBy( u => u.Sort ).ThenBy( u => u.Id )
			.ToListAsync();

	/// <summary>Moves <paramref name="update"/> after the update <paramref name="after"/> names (or first) and numbers the list's Sort from 1.</summary>
	/// <param name="after">An update's id, or <see cref="First"/>; one no longer in the list puts it last.</param>
	public static void Place( List<Update> current, Update update, int after )
	{
		current.Remove( update );
		var index = after == First ? 0 : current.FindIndex( u => u.Id == after ) + 1;
		current.Insert( index == 0 && after != First ? current.Count : index, update );

		for ( var i = 0; i < current.Count; i++ )
		{
			current[ i ].Sort = i + 1;
		}
	}

	/// <returns>The Sort the editors' preview gives the update so it shows after <paramref name="after"/>; ties go to the update being edited.</returns>
	public static int PreviewSort( IReadOnlyList<Update> current, int after ) =>
		after == First
			? ( current.Count == 0 ? 1 : current.Min( u => u.Sort ) - 1 )
			: current.FirstOrDefault( u => u.Id == after )?.Sort ?? ( current.Count == 0 ? 1 : current.Max( u => u.Sort ) + 1 );
}
