using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Admin.WhatsNew;

/// <summary>The editors' live What's New section, rendered by <c>_WhatsNewPreview</c>.</summary>
/// <param name="NotLiveNote">"Not live today: …" when the update being edited doesn't show today; null when it does.</param>
public sealed record UpdatePreview( WhatsNewBuilder.Section Section, string? NotLiveNote )
{
	/// <param name="editing">The update as its form reads, untracked; Id 0 and the next sort when adding.</param>
	public static async Task<UpdatePreview> BuildAsync( RtcDbContext db, TimeProvider time, IReadOnlyList<DataValues.Value> values, string pathBase, Update editing )
	{
		var today = ClubTime.Today( time );
		var visibility = Visibility.For( editing.ShowFrom, editing.ShowUntil, today );
		var section = await WhatsNewBuilder.BuildAsync( db, today, DataValues.ByName( values ), preview: true, pathBase, editing );

		return new( section, visibility.IsLive ? null : $"Not live today: {visibility.Text}" );
	}

	/// <returns>The sort a new update gets: after every other.</returns>
	public static async Task<int> NextSortAsync( RtcDbContext db ) =>
		( await db.Updates.MaxAsync( u => (int?)u.Sort ) ?? 0 ) + 1;
}
