using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Pros;
using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.ServicePages;

/// <summary>What <c>Shared/Public/_LessonsPage</c> shows, on the site and in the admin's live preview.</summary>
/// <param name="Sites">Indoor, then Outdoor.</param>
public sealed record LessonsPage( PriceGroups.Group Group, IReadOnlyList<PublicLayout.SiteInfo> Sites, IReadOnlyList<ProCard> Pros )
{
	/// <param name="edit">Applies a group's unsaved changes, for the preview.</param>
	/// <returns>Null when the Private Lessons group is gone.</returns>
	public static async Task<LessonsPage?> LoadAsync( RtcDbContext db, SiteValuesCache.Snapshot values, string pathBase, Func<PriceGroups.Group, PriceGroups.Group>? edit = null )
	{
		var sites = await db.Sites.AsNoTracking().OrderBy( s => s.Id ).ToListAsync();
		var indoor = sites.Single( s => s.Code == "indoor" );
		var groups = await PriceGroups.LoadAsync( db, indoor, values.Texts( indoor.Code ), pathBase, PriceGroup.PrivatesCode );
		if ( groups.Count == 0 ) return null;

		return new LessonsPage(
			edit is null ? groups[ 0 ] : edit( groups[ 0 ] ),
			[ .. sites.Select( PublicLayout.Info ) ],
			[ .. ( await ProCards.ActiveAsync( db ) ).Select( p => ProCards.For( p ) ) ]
		);
	}
}

/// <summary>What <c>Shared/Public/_PartiesPage</c> shows, on the site and in the admin's live preview.</summary>
/// <param name="Groups">Parties, then Birthday Parties, whichever exist.</param>
/// <param name="Sites">Indoor, then Outdoor.</param>
public sealed record PartiesPage( IReadOnlyList<PriceGroups.Group> Groups, IReadOnlyList<PublicLayout.SiteInfo> Sites )
{
	public const string Title = "Parties & Birthdays";

	/// <param name="edit">Applies a group's unsaved changes, for the preview.</param>
	public static async Task<PartiesPage> LoadAsync( RtcDbContext db, SiteValuesCache.Snapshot values, string pathBase, Func<PriceGroups.Group, PriceGroups.Group>? edit = null )
	{
		var sites = await db.Sites.AsNoTracking().OrderBy( s => s.Id ).ToListAsync();
		var indoor = sites.Single( s => s.Code == "indoor" );
		var groups = await PriceGroups.LoadAsync( db, indoor, values.Texts( indoor.Code ), pathBase, PriceGroup.PartiesCode, PriceGroup.BirthdaysCode );

		return new PartiesPage( edit is null ? groups : [ .. groups.Select( edit ) ], [ .. sites.Select( PublicLayout.Info ) ] );
	}
}
