using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Rtc.Web.Pages.Events;

/// <summary>An event's page (<c>/events/{slug}</c>, its latest date) and each earlier date's page (<c>/events/{slug}/{year}</c>).</summary>
public sealed class EventModel( RtcDbContext db, TimeProvider time, SiteValuesCache valuesCache ) : PageModel
{
	public EventPage EventPage { get; private set; } = null!;

	public async Task<IActionResult> OnGetAsync( string slug, int? year )
	{
		var today = ClubTime.Today( time );
		var values = valuesCache.Get( db );
		var all = await EventList.LoadAsync( db, values, Request.PathBase, today );
		var dates = all.Where( d => string.Equals( d.Event.Slug, slug, StringComparison.OrdinalIgnoreCase ) ).ToList();
		if ( dates.Count == 0 ) return NotFound();

		var latest = dates.Single( d => d.IsLatest );
		var shown = latest;

		if ( year is { } shownYear )
		{
			if ( dates.Where( d => !d.IsLatest ).OrderByDescending( d => d.First ).FirstOrDefault( d => d.Year == shownYear ) is not { } earlier )
			{
				return latest.Year == shownYear ? Redirect( Url.Content( latest.Path ) ) : NotFound();
			}

			shown = earlier;
		}

		EventPage = EventPage.For( all, shown, values, Request.PathBase, today );

		return Page();
	}
}
