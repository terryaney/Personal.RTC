using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Admin.History;
using Rtc.Web.Pages.Shared;
using static Rtc.Web.Pages.Admin.Forms.FormValues;

namespace Rtc.Web.Pages.Admin.WhatsNew;

/// <summary>An update that promotes an event: its title and dates come from the event.</summary>
public sealed class EventModel( RtcDbContext db, TimeProvider time, MediaLibrary media, BrochureDrafts drafts ) : PageModel
{
	// No [EditsTable]: History labels these columns from the normal update's form, and EventOccurrenceId from its shared label.
	public sealed class EventInput
	{
		public const string EventRule = "Pick the event to promote.";
		public const string ShowFromRule = "Enter the date to start showing it.";
		public const string ShowUntilRule = "Enter a date on or after Show From, or leave it blank to show it until the event ends.";

		[Required, Rule( EventRule ), Display( Name = "Event" )]
		public int? EventOccurrenceId { get; set; }

		[Required, Rule( ShowFromRule ), Display( Name = "Show From" )]
		public DateOnly? ShowFrom { get; set; }

		[Rule( ShowUntilRule ), Display( Name = "Show Until" )]
		public DateOnly? ShowUntil { get; set; }

		[Rule( PhotoLists.ImageRule ), Display( Name = "Images" )]
		public List<int> ImageIds { get; set; } = [];

		[Rule( ItemModel.FlyerRule ), Display( Name = "Image Shown As" )]
		public UpdateImageStyle ImageShownAs { get; set; }

		[Range( 10, 100 ), Rule( "Enter a whole number from 10 to 100, or leave it blank." ), Display( Name = "Flyer Show %" )]
		public int? FlyerShowPercent { get; set; }

		[StringLength( 10000 ), Rule( StaffText.Rule ), Display( Name = "Additional Notes" )]
		public string? Body { get; set; }

		/// <summary>Saved on the first image (<see cref="MediaFile.Focus"/>), not the update.</summary>
		[Rule( CropField.Rule )]
		public int? Crop { get; set; }
	}

	public sealed record PreviewRequest( string? Text );

	/// <param name="Label">"Title · Jun 19, 2026".</param>
	/// <param name="Id">The occurrence's id.</param>
	/// <param name="EndDate">The occurrence's last day, which a blank Show Until defaults to.</param>
	public sealed record EventOption( int Id, string Label, string Title, DateOnly? EndDate );

	[BindProperty( SupportsGet = true )]
	public int? Id { get; set; }

	[BindProperty]
	public EventInput Input { get; set; } = new();

	/// <summary>Where a new or expired promotion goes once its dates keep it from expiring: an update's id, or <see cref="UpdateOrder.First"/>.</summary>
	[BindProperty, Display( Name = "Show After" )]
	public int ShowAfter { get; set; } = UpdateOrder.First;

	/// <summary>The promotion is new or expired, so the form offers Show After.</summary>
	public bool Placing { get; private set; }

	public IReadOnlyList<SelectListItem> ShowAfterChoices { get; private set; } = [];

	private List<Update> current = [];

	public IReadOnlyList<DataValues.Value> Values { get; private set; } = [];

	public PhotoLists.Field Images { get; private set; } = null!;

	public CropField Crop => ItemModel.CropFor( Images, Input.Crop );

	public IReadOnlyList<EventOption> Events { get; private set; } = [];

	public StaffText.Result Preview { get; private set; } = new( "", [] );

	public UpdatePreview Section { get; private set; } = null!;

	/// <summary>The saved update; null when adding.</summary>
	public Update? Current { get; private set; }

	public const string AddHeading = "Promote Event";
	/// <returns>The occurrences the picker offers: those not deleted that haven't ended, or have no date.</returns>
	public static IQueryable<EventOccurrence> Promotable( RtcDbContext db, DateOnly today ) =>
		db.EventOccurrences.Where( o => !o.IsDeleted && !o.Event.IsDeleted && ( ( o.LastDate ?? o.FirstDate ) == null || ( o.LastDate ?? o.FirstDate ) >= today ) );

	public static string EditHeadingFor( string eventTitle ) => $"Edit {eventTitle} Promotion";

	public string Heading => Current?.EventOccurrence is { } linked ? EditHeadingFor( linked.Event.Title ) : AddHeading;

	/// <summary>The promoted event's title, once one is picked.</summary>
	public string CrumbTitle => Current?.EventOccurrence?.Event.Title ?? Events.FirstOrDefault( e => e.Id == Input.EventOccurrenceId )?.Title ?? Heading;

	public string HandlerUrl( IUrlHelper url, string handler ) => UpdateLinks.HandlerUrl( url, "/Admin/WhatsNew/Event", Id, handler );

	public async Task<IActionResult> OnGetAsync()
	{
		var update = await LoadAsync();

		if ( Id is not null && update is null ) return NotFound();

		if ( update is { EventOccurrenceId: null } ) return RedirectToPage( "/Admin/WhatsNew/Item", new { site = AdminSite.Club, id = Id } );

		if ( update is not null )
		{
			Input = new EventInput
			{
				EventOccurrenceId = update.EventOccurrenceId,
				ShowFrom = update.ShowFrom,
				ShowUntil = update.ShowUntil,
				ImageIds = await PhotoLists.ImageIdsAsync( db, Owner ),
				ImageShownAs = update.ImageShownAs,
				FlyerShowPercent = update.FlyerShowPercent,
				Body = update.Body
			};
		}

		Preview = Render( Input.Body );
		Images = await LoadImagesAsync();
		Input.Crop = Images.Rows.FirstOrDefault()?.Focus;
		Section = await SectionAsync();

		return Page();
	}

	public async Task<IActionResult> OnPostAsync()
	{
		var update = await LoadAsync();

		if ( Id is not null && update is null || update is { EventOccurrenceId: null } ) return NotFound();

		var body = Text( Input.Body );
		var picked = Events.FirstOrDefault( e => e.Id == Input.EventOccurrenceId );
		var showUntil = Input.ShowUntil ?? ( update?.EventOccurrence is { } promoted ? promoted.LastDate ?? promoted.FirstDate : picked?.EndDate );
		Preview = Render( body );

		if ( update is null && Input.EventOccurrenceId is not null && picked is null )
		{
			AddError( nameof( Input.EventOccurrenceId ), EventInput.EventRule );
		}

		if ( Preview.Blocks )
		{
			AddError( nameof( Input.Body ), StaffText.Rule );
		}

		if ( await PhotoLists.RefusedAsync( media, Input.ImageIds ) )
		{
			AddError( nameof( Input.ImageIds ), PhotoLists.ImageRule );
		}

		if ( Input.ImageShownAs != UpdateImageStyle.Thumbnail && Input.ImageIds.Count == 0 )
		{
			AddError( nameof( Input.ImageShownAs ), ItemModel.FlyerRule );
		}

		if ( Input.ShowFrom > showUntil )
		{
			AddError( nameof( Input.ShowUntil ), EventInput.ShowUntilRule );
		}

		if ( !PhotoFocus.IsStep( Input.Crop ) )
		{
			AddError( nameof( Input.Crop ), CropField.Rule );
		}

		if ( !ModelState.IsValid )
		{
			Section = await SectionAsync();
			Images = await LoadImagesAsync();
			return Page();
		}

		var linked = await db.EventOccurrences.Include( o => o.Event ).SingleAsync( o => o.Id == Input.EventOccurrenceId );
		var adding = update is null;

		if ( update is null )
		{
			update = new Update { Title = "", Sort = await UpdatePreview.NextSortAsync( db ) };
			db.Updates.Add( update );
		}

		update.EventOccurrence = linked;
		update.EventOccurrenceId = linked.Id;
		update.Title = linked.Event.Title;
		update.Label = null;
		update.Body = body;
		update.ShowFrom = Input.ShowFrom;
		update.ShowUntil = showUntil;
		update.ImageShownAs = Input.ImageShownAs;
		update.FlyerShowPercent = Input.FlyerShowPercent;

		if ( Placing && !UpdateOrder.IsExpired( update.ShowUntil, ClubTime.Today( time ) ) )
		{
			UpdateOrder.Place( current, update, ShowAfter );
		}

		var name = UpdateLinks.EventName( linked );
		var changedBy = User.FindFirstValue( ClaimTypes.Email )!;
		var changedAt = ClubTime.Now( time );
		var cropped = await Media.MediaCrop.SetAsync( db, Input.ImageIds.Count > 0 ? Input.ImageIds[ 0 ] : (int?)null, Input.Crop, changedBy, changedAt );

		if ( adding )
		{
			await db.SaveChangesAsync();
			ContentHistoryWriter.AddCreated( db, update, IndexModel.Title, update.Title, changedBy, changedAt );
			await PhotoLists.SyncAsync( db, new( PhotoList.Update, UpdateId: update.Id ), Input.ImageIds, changedBy, changedAt );
		}
		else
		{
			var fieldsChanged = ContentHistoryWriter.AddChanges( db, update, IndexModel.Title, update.Title, changedBy, changedAt );
			var imagesChanged = await PhotoLists.SyncAsync( db, Owner, Input.ImageIds, changedBy, changedAt );

			if ( !fieldsChanged && !imagesChanged && cropped is null )
			{
				TempData[ "Message" ] = ContentHistoryWriter.NothingChanged;
				return RedirectToPage( "/Admin/WhatsNew/Index", new { site = AdminSite.Club } );
			}
		}

		await db.SaveChangesAsync();

		if ( cropped is { } croppedId )
		{
			await drafts.SyncMediaFilesAsync( [ croppedId ] );
		}

		TempData[ "Message" ] = adding ? $"Added {name}." : $"Saved {name}.";

		return RedirectToPage( "/Admin/WhatsNew/Index", new { site = AdminSite.Club } );
	}

	public async Task<IActionResult> OnPostPreviewAsync( [FromBody] PreviewRequest request )
	{
		Values = await DataValues.LoadAsync( db );
		var result = Render( request.Text );

		return new JsonResult( new { html = result.Html, problems = result.Problems.Select( p => new { message = p.Message, blocks = p.Blocks } ) } );
	}

	public async Task<IActionResult> OnPostWhatsNewAsync()
	{
		await LoadAsync();

		return Partial( "_WhatsNewPreview", await SectionAsync() );
	}

	/// <summary>The promotion's image list; one being added owns none yet.</summary>
	private PhotoLists.Owner Owner => new( PhotoList.Update, UpdateId: Current?.Id ?? 0 );

	private Task<PhotoLists.Field> LoadImagesAsync() =>
		PhotoLists.LoadFieldAsync( media, Owner, $"{nameof( Input )}.{nameof( Input.ImageIds )}", Input.ImageIds );

	private void AddError( string property, string message ) =>
		ModelState.AddModelError( $"{nameof( Input )}.{property}", message );

	private StaffText.Result Render( string? body ) =>
		UpdateText.Render( body, DataValues.ByName( Values ), preview: true, Request.PathBase );

	private async Task<UpdatePreview> SectionAsync()
	{
		var linked = Input.EventOccurrenceId is { } occurrenceId
			? await db.EventOccurrences.AsNoTracking().Include( o => o.Event ).ThenInclude( e => e.Site ).Include( o => o.EntryFormDocument ).SingleOrDefaultAsync( o => o.Id == occurrenceId )
			: null;

		return await UpdatePreview.BuildAsync( db, time, Values, Request.PathBase, new Update
		{
			Id = Current?.Id ?? 0,
			Title = linked?.Event.Title ?? "",
			Body = Text( Input.Body ),
			ShowFrom = Input.ShowFrom,
			ShowUntil = Input.ShowUntil ?? linked?.LastDate ?? linked?.FirstDate,
			EventOccurrenceId = linked?.Id,
			EventOccurrence = linked,
			IsFeatured = Current?.IsFeatured ?? false,
			FeatureFigure = Current?.FeatureFigure,
			FeatureFigureNote = Current?.FeatureFigureNote,
			ShowAsBanner = Current?.ShowAsBanner ?? false,
			BannerText = Current?.BannerText,
			BannerLinkText = Current?.BannerLinkText,
			BannerLinkUrl = Current?.BannerLinkUrl,
			ImageShownAs = Input.ImageShownAs,
			FlyerShowPercent = Input.FlyerShowPercent,
			Sort = Placing && !UpdateOrder.IsExpired( Input.ShowUntil ?? linked?.LastDate ?? linked?.FirstDate, ClubTime.Today( time ) )
				? UpdateOrder.PreviewSort( current, ShowAfter )
				: Current?.Sort ?? await UpdatePreview.NextSortAsync( db )
		}, Input.ImageIds, Input.Crop );
	}

	/// <returns>The tracked update in the route, with its event, the values and the events the picker offers loaded; null when adding or not found.</returns>
	private async Task<Update?> LoadAsync()
	{
		var today = ClubTime.Today( time );
		Values = await DataValues.LoadAsync( db );
		Events =
		[
			.. ( await Promotable( db, today ).AsNoTracking().Include( o => o.Event )
				.OrderByDescending( o => o.FirstDate ).ThenBy( o => o.Event.Title )
				.ToListAsync() )
				.Select( o => new EventOption( o.Id, UpdateLinks.EventName( o ), o.Event.Title, o.LastDate ?? o.FirstDate ) )
		];
		Current = Id is null ? null : await db.Updates.Include( u => u.EventOccurrence ).ThenInclude( o => o!.Event ).SingleOrDefaultAsync( u => u.Id == Id && !u.IsDeleted );
		current = await UpdateOrder.CurrentAsync( db, today );
		Placing = Current is null || UpdateOrder.IsExpired( Current.ShowUntil, today );
		ShowAfterChoices = UpdateOrder.Choices( current, Current?.Id );

		// A promotion's occurrence can't change, so its form has no picker and posts no EventOccurrenceId.
		if ( Current?.EventOccurrenceId is { } occurrenceId )
		{
			Input.EventOccurrenceId = occurrenceId;
			ModelState.Remove( $"{nameof( Input )}.{nameof( Input.EventOccurrenceId )}" );
		}

		return Current;
	}
}
