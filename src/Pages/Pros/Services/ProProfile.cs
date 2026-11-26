using Rtc.Web.Pages.Programs;
using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.Pros;

/// <summary>What <c>Shared/Public/_ProProfile</c> shows: a pro page's navy band.</summary>
/// <param name="Facts">Birthplace, Resides and Education, each left out when empty.</param>
public sealed record ProProfile( ProCard Pro, IReadOnlyList<KeyFacts.Fact> Facts )
{
	public static ProProfile For( Pro pro ) => new(
		ProCards.For( pro, isCurrent: true ),
		[ .. new[] { ( "Birthplace", pro.Birthplace ), ( "Resides", pro.Resides ), ( "Education", pro.Education ) }
			.Where( f => !string.IsNullOrWhiteSpace( f.Item2 ) )
			.Select( f => new KeyFacts.Fact( f.Item1, f.Item2!.Trim() ) ) ]
	);
}
