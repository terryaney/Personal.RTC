using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Home;
using Rtc.Web.Pages.Programs;

namespace Rtc.Web.Pages.Admin.Components;

public sealed class IndexModel( RtcDbContext db, TimeProvider time, SiteValuesCache valuesCache ) : PageModel
{
	public const string Title = "Component Sheet";

	public DateOnly Today { get; private set; }

	public KeyFacts.View Facts { get; private set; } = null!;

	/// <summary>Junior Development's two schedules.</summary>
	public IReadOnlyList<ProgramModel.Schedule> Schedules { get; private set; } = [];

	/// <summary>Live Ball Games' one schedule: no sessions, one level.</summary>
	public IReadOnlyList<ProgramModel.Schedule> DropIn { get; private set; } = [];

	/// <summary>The real Home Page photos, up to five.</summary>
	public IReadOnlyList<Home.IndexModel.ClubPhoto> Photos { get; private set; } = [];

	/// <summary>The real sites, as Home shows them.</summary>
	public IReadOnlyList<SiteCards.Card> Sites { get; private set; } = [];

	public Samples.EventSheet Events { get; private set; } = null!;

	public WhatsNewBuilder.Section WhatsNew { get; private set; } = null!;

	/// <summary>The page's one photo viewer, for the Events and What's New samples.</summary>
	public Shared.PhotoViewer Viewer => new( [ .. Events.Viewer.Galleries, .. WhatsNew.Viewer.Galleries, Home.IndexModel.ClubGalleryFor( Photos ) ] );

	public async Task OnGetAsync()
	{
		Today = ClubTime.Today( time );

		var site = Samples.Site( Today );
		var season = Samples.Season( Today );
		var program = Samples.JuniorDevelopment( Today );
		var dropIn = Samples.LiveBall();

		Facts = KeyFacts.For( site, program, Samples.Juniors( program ), Today );
		Schedules = [ .. program.Schedules.Select( ( s, i ) => ProgramModel.ScheduleFor( $"kit-schedule-{i + 1}", site, program, s, season, true, Samples.Values, "", Today ) ) ];
		DropIn = [ ProgramModel.ScheduleFor( "kit-drop-in", site, dropIn, dropIn.Schedules[ 0 ], season, false, Samples.Values, "", Today ) ];

		Photos = await db.Photos.AsNoTracking()
			.Where( p => p.List == PhotoList.Home && p.Active && !p.MediaFile.IsDeleted )
			.OrderBy( p => p.Sort )
			.Take( 5 )
			.Select( p => new Home.IndexModel.ClubPhoto( "~/" + p.MediaFile.FilePath, "~/" + ( p.MediaFile.ThumbPath ?? p.MediaFile.FilePath ), p.MediaFile.Caption, p.MediaFile.Focus ) )
			.ToListAsync();

		var sites = await db.Sites.AsNoTracking().Include( s => s.Photo ).OrderBy( s => s.Id ).ToListAsync();
		Sites = await SiteCards.LoadAsync( db, sites, valuesCache.Get( db ).Texts( null ), Request.PathBase, Today );
		Events = Samples.Events( Photos, Today );
		WhatsNew = Samples.WhatsNew( Photos, Today );
	}
}
