using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Admin.History;
using static Rtc.Web.Pages.Admin.Forms.FormValues;

namespace Rtc.Web.Pages.Admin.WhatsNew;

/// <summary>An update that promotes an event: its title and dates come from the event.</summary>
public sealed class EventModel( RtcDbContext db, TimeProvider time, MediaLibrary media ) : PageModel
{
	// No [EditsTable]: History labels these columns from the normal update's form, and EventId from its shared label.
	public sealed class EventInput
	{
		public const string EventRule = "Pick the event to promote.";
		public const string ShowFromRule = "Enter the date to start showing it.";
		public const string ShowUntilRule = "Enter a date on or after Show From, or leave it blank to show it until the event ends.";

		[Required, Rule( EventRule ), Display( Name = "Event" )]
		public int? EventId { get; set; }

		[Required, Rule( ShowFromRule ), Display( Name = "Show From" )]
		public DateOnly? ShowFrom { get; set; }

		[Rule( ShowUntilRule ), Display( Name = "Show Until" )]
		public DateOnly? ShowUntil { get; set; }

		[StringLength( 500 ), Rule( MediaLibrary.PickRule ), Display( Name = "Image" )]
		public string? ImagePath { get; set; }

		[StringLength( 10000 ), Rule( StaffText.Rule ), Display( Name = "Additional Notes" )]
		public string? Body { get; set; }
	}

	public sealed record PreviewRequest( string? Text );

	/// <param name="Label">"Title · Jun 19, 2026".</param>
	/// <param name="EndDate">The event's last day, which a blank Show Until defaults to.</param>
	public sealed record EventOption( int Id, string Label, DateOnly? EndDate );

	[BindProperty( SupportsGet = true )]
	public int? Id { get; set; }

	[BindProperty]
	public EventInput Input { get; set; } = new();

	public IReadOnlyList<DataValues.Value> Values { get; private set; } = [];

	public MediaLibrary.PickerList Images { get; private set; } = new( [], false );

	public IReadOnlyList<EventOption> Events { get; private set; } = [];

	public StaffText.Result Preview { get; private set; } = new( "", [] );

	public UpdatePreview Section { get; private set; } = null!;

	/// <summary>The saved update; null when adding.</summary>
	public Update? Current { get; private set; }

	public const string AddHeading = "Promote Event";
	/// <returns>The events the picker offers: those that haven't ended, or have no date.</returns>
	public static IQueryable<Event> Promotable( RtcDbContext db, DateOnly today ) =>
		db.Events.Where( e => ( e.LastDate ?? e.FirstDate ) == null || ( e.LastDate ?? e.FirstDate ) >= today );

	public static string EditHeadingFor( string eventTitle ) => $"Edit {eventTitle} Promotion";

	public string Heading => Current?.Event is { } linked ? EditHeadingFor( linked.Title ) : AddHeading;

	public string HandlerUrl( IUrlHelper url, string handler ) => UpdateLinks.HandlerUrl( url, "/Admin/WhatsNew/Event", Id, handler );

	public async Task<IActionResult> OnGetAsync()
	{
		var update = await LoadAsync();

		if ( Id is not null && update is null ) return NotFound();

		if ( update is { EventId: null } ) return RedirectToPage( "/Admin/WhatsNew/Item", new { site = AdminSite.Club, id = Id } );

		if ( update is not null )
		{
			Input = new EventInput
			{
				EventId = update.EventId,
				ShowFrom = update.ShowFrom,
				ShowUntil = update.ShowUntil,
				ImagePath = update.ImagePath,
				Body = update.Body
			};
		}

		Preview = Render( Input.Body );
		Section = await SectionAsync();
		Images = await media.PickerAsync( Text( Input.ImagePath ) );

		return Page();
	}

	public async Task<IActionResult> OnPostAsync()
	{
		var update = await LoadAsync();

		if ( Id is not null && update is null || update is { EventId: null } ) return NotFound();

		var body = Text( Input.Body );
		var picked = Events.FirstOrDefault( e => e.Id == Input.EventId );
		var showUntil = Input.ShowUntil ?? ( update?.Event is { } promoted ? promoted.LastDate ?? promoted.FirstDate : picked?.EndDate );
		Preview = Render( body );

		if ( update is null && Input.EventId is not null && picked is null )
		{
			AddError( nameof( Input.EventId ), EventInput.EventRule );
		}

		if ( Preview.Blocks )
		{
			AddError( nameof( Input.Body ), StaffText.Rule );
		}

		if ( Text( Input.ImagePath ) is { } image && !await media.ExistsAsync( image ) )
		{
			AddError( nameof( Input.ImagePath ), MediaLibrary.PickRule );
		}

		if ( Input.ShowFrom > showUntil )
		{
			AddError( nameof( Input.ShowUntil ), EventInput.ShowUntilRule );
		}

		if ( !ModelState.IsValid )
		{
			Section = await SectionAsync();
			Images = await media.PickerAsync( Text( Input.ImagePath ) );
			return Page();
		}

		var linked = await db.Events.SingleAsync( e => e.Id == Input.EventId );
		var adding = update is null;

		if ( update is null )
		{
			update = new Update { Title = "", Sort = await UpdatePreview.NextSortAsync( db ) };
			db.Updates.Add( update );
		}

		update.Event = linked;
		update.EventId = linked.Id;
		update.Title = linked.Title;
		update.Label = null;
		update.Body = body;
		update.ShowFrom = Input.ShowFrom;
		update.ShowUntil = showUntil;
		update.ImagePath = Text( Input.ImagePath );

		var name = UpdateLinks.EventName( linked );
		var changedBy = User.FindFirstValue( ClaimTypes.Email )!;

		if ( adding )
		{
			await db.SaveChangesAsync();
			ContentHistoryWriter.AddCreated( db, update, IndexModel.Title, update.Title, changedBy, ClubTime.Now( time ) );
		}
		else if ( !ContentHistoryWriter.AddChanges( db, update, IndexModel.Title, update.Title, changedBy, ClubTime.Now( time ) ) )
		{
			TempData[ "Message" ] = ContentHistoryWriter.NothingChanged;
			return RedirectToPage( "/Admin/WhatsNew/Index", new { site = AdminSite.Club } );
		}

		await db.SaveChangesAsync();

		TempData[ "Message" ] = adding ? $"Added {name}." : $"Saved {name}.";

		return RedirectToPage( "/Admin/WhatsNew/Index", new { site = AdminSite.Club } );
	}

	public async Task<IActionResult> OnPostPreviewAsync( [FromBody] PreviewRequest request )
	{
		Values = await DataValues.LoadAsync( db );
		var result = Render( request.Text );

		return new JsonResult( new { html = result.Html, problems = result.Problems.Select( p => new { message = p.Message, blocks = p.Blocks } ) } );
	}

	public async Task<IActionResult> OnGetImagesAsync( string? q ) =>
		new JsonResult( ( await media.SearchAsync( q ) ).Select( i => new { path = i.Path, fileName = i.FileName, caption = i.Caption, thumb = Url.Content( $"~/{i.ThumbPath}" ) } ) );

	public async Task<IActionResult> OnPostWhatsNewAsync()
	{
		await LoadAsync();

		return Partial( "_WhatsNewPreview", await SectionAsync() );
	}

	private void AddError( string property, string message ) =>
		ModelState.AddModelError( $"{nameof( Input )}.{property}", message );

	private StaffText.Result Render( string? body ) =>
		StaffText.Render( body, DataValues.ByName( Values ), preview: true, Request.PathBase );

	private async Task<UpdatePreview> SectionAsync()
	{
		var linked = Input.EventId is { } eventId
			? await db.Events.AsNoTracking().Include( e => e.Site ).Include( e => e.EntryFormDocument ).SingleOrDefaultAsync( e => e.Id == eventId )
			: null;

		return await UpdatePreview.BuildAsync( db, time, Values, Request.PathBase, new Update
		{
			Id = Current?.Id ?? 0,
			Title = linked?.Title ?? "",
			Body = Text( Input.Body ),
			ShowFrom = Input.ShowFrom,
			ShowUntil = Input.ShowUntil ?? linked?.LastDate ?? linked?.FirstDate,
			EventId = linked?.Id,
			Event = linked,
			IsFeatured = Current?.IsFeatured ?? false,
			FeatureFigure = Current?.FeatureFigure,
			FeatureFigureNote = Current?.FeatureFigureNote,
			ImagePath = Text( Input.ImagePath ),
			Sort = Current?.Sort ?? await UpdatePreview.NextSortAsync( db )
		} );
	}

	/// <returns>The tracked update in the route, with its event, the values and the events the picker offers loaded; null when adding or not found.</returns>
	private async Task<Update?> LoadAsync()
	{
		var today = ClubTime.Today( time );
		Values = await DataValues.LoadAsync( db );
		Events =
		[
			.. ( await Promotable( db, today ).AsNoTracking()
				.OrderByDescending( e => e.FirstDate ).ThenBy( e => e.Title )
				.ToListAsync() )
				.Select( e => new EventOption( e.Id, UpdateLinks.EventName( e ), e.LastDate ?? e.FirstDate ) )
		];
		Current = Id is null ? null : await db.Updates.Include( u => u.Event ).SingleOrDefaultAsync( u => u.Id == Id && !u.IsDeleted );

		// A promotion's event can't change, so its form has no picker and posts no EventId.
		if ( Current?.EventId is { } eventId )
		{
			Input.EventId = eventId;
			ModelState.Remove( $"{nameof( Input )}.{nameof( Input.EventId )}" );
		}

		return Current;
	}
}
