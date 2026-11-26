using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.Events;

/// <summary>An event's page (<c>/events/{slug}</c>, its latest date) and each earlier date's page (<c>/events/{slug}/{year}</c>).</summary>
public sealed class EventModel( RtcDbContext db, TimeProvider time, SiteValuesCache valuesCache ) : PageModel
{
	public const int MoreEvents = 3;

	/// <summary>The date this page shows.</summary>
	public EventList.Dated Date { get; private set; } = null!;

	/// <summary>An earlier year's page: no event text and no More Events.</summary>
	public bool IsYearPage { get; private set; }

	public EventBand Band { get; private set; } = null!;

	/// <summary>The event page's text, when no Closing Summary replaces it; empty on a year's page.</summary>
	public string TextHtml { get; private set; } = "";

	public string PhotosTitle { get; private set; } = "";

	public IReadOnlyList<PhotoViewer.Shot> Shots { get; private set; } = [];

	/// <summary>Null when the event has no earlier date.</summary>
	public PreviousYears? Years { get; private set; }

	/// <summary>Other events' dates, Coming Up's then Earlier This Year's; empty on a year's page.</summary>
	public IReadOnlyList<EventTile> More { get; private set; } = [];

	public PhotoViewer Viewer { get; private set; } = new( [] );

	public async Task<IActionResult> OnGetAsync( string slug, int? year )
	{
		var today = ClubTime.Today( time );
		var values = valuesCache.Get( db );
		var all = await EventList.LoadAsync( db, values, Request.PathBase, today );
		var dates = all.Where( d => string.Equals( d.Event.Slug, slug, StringComparison.OrdinalIgnoreCase ) ).ToList();
		if ( dates.Count == 0 ) return NotFound();

		var latest = dates.Single( d => d.IsLatest );
		var earlier = dates.Where( d => !d.IsLatest ).OrderByDescending( d => d.First ).ToList();
		var random = Random.Shared;

		if ( year is { } shownYear )
		{
			if ( earlier.FirstOrDefault( d => d.Year == shownYear ) is not { } shown )
			{
				return latest.Year == shownYear ? Redirect( Url.Content( latest.Path ) ) : NotFound();
			}

			Date = shown;
			IsYearPage = true;
			Band = EventBand.ForYear( shown, latest.Year == today.Year ? latest : null, shown.Photos.Count == 0 ? null : shown.Photos[ random.Next( shown.Photos.Count ) ] );
			PhotosTitle = "Event Photos";
			Years = PreviousYears.For( earlier, shown, random );
		}
		else
		{
			Date = latest;
			Band = EventBand.ForEvent( latest, today );
			TextHtml = latest.SummaryHtml != "" ? "" : StaffText.Render( latest.Occurrence.Body, values.Texts( latest.Event.Site?.Code ), false, Request.PathBase ).Html;
			PhotosTitle = latest.Year == today.Year ? "This Year’s Photos" : "Event Photos";
			Years = earlier.Count == 0 ? null : PreviousYears.For( earlier, null, random );
			More =
			[
				.. EventList.ComingUp( all ).Concat( EventList.PastIn( all, today.Year ) )
					.Where( d => d.Event.Id != latest.Event.Id )
					.Take( MoreEvents )
					.Select( d => EventTile.For( d, today ) )
			];
		}

		Shots = [ .. Date.Photos.Select( ( p, i ) => new PhotoViewer.Shot( Date.GalleryKey, i, Date.Photos.Count, p ) ) ];
		Viewer = new( Date.Photos.Count == 0 ? [] : [ Date.Gallery ] );

		return Page();
	}
}
