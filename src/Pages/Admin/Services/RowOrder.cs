namespace Rtc.Web.Pages.Admin;

/// <summary>Saves a list's order after a grip drag: the page posts every row's id in the new order.</summary>
public static class RowOrder
{
	public const string StaleMessage = "The list changed since this page opened, so the new order wasn't saved. Here it is as it stands now.";

	/// <param name="rows">The rows the page lists, in any order.</param>
	/// <param name="ids">Every listed row's id, in the new order.</param>
	/// <returns>False, and nothing changed, when <paramref name="ids"/> isn't exactly the listed rows.</returns>
	public static bool Apply<T>( IReadOnlyList<T> rows, IReadOnlyList<int> ids, Func<T, int> idOf, Action<T, int> setSort )
	{
		if ( !ids.Order().SequenceEqual( rows.Select( idOf ).Order() ) ) return false;

		var byId = rows.ToDictionary( idOf );

		for ( var i = 0; i < ids.Count; i++ )
		{
			setSort( byId[ ids[ i ] ], i + 1 );
		}

		return true;
	}
}
