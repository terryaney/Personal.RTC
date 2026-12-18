using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.ServicePages;
using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.Pros;

/// <summary>What <c>Shared/Public/_ProPage</c> shows: a pro's page under the site's header, on the site and in the admin's live preview.</summary>
/// <param name="Pros">Every pro shown, this one marked.</param>
/// <param name="Lessons">The Private Lessons group's prices; null when the group is gone.</param>
public sealed record ProPage( ProProfile Profile, IReadOnlyList<ProBio.Section> Sections, IReadOnlyList<ProCard> Pros, PublicLayout.SiteInfo Indoor, string FirstName, PriceGroups.Group? Lessons )
{
	/// <param name="pro">With its Photo; an unsaved one (Id 0) or one not in <paramref name="pros"/> is added last.</param>
	/// <param name="pros">The pros the public site shows (<see cref="ProCards.ActiveAsync"/>).</param>
	public static async Task<ProPage> LoadAsync( RtcDbContext db, SiteValuesCache.Snapshot values, string pathBase, Pro pro, IReadOnlyList<Pro> pros )
	{
		var indoor = await db.Sites.AsNoTracking().SingleAsync( s => s.Code == "indoor" );
		var shown = pro.Id != 0 && pros.Any( p => p.Id == pro.Id ) ? pros.Select( p => p.Id == pro.Id ? pro : p ) : [ .. pros, pro ];

		return new ProPage(
			ProProfile.For( pro ),
			ProBio.For( pro.Bio, values.Texts( null ), pathBase ),
			[ .. shown.Select( p => ProCards.For( p, p == pro ) ) ],
			PublicLayout.Info( indoor ),
			ProCards.FirstName( pro.Name ),
			( await PriceGroups.LoadAsync( db, indoor, values.Texts( indoor.Code ), pathBase, PriceGroup.PrivatesCode ) ).FirstOrDefault()
		);
	}
}
