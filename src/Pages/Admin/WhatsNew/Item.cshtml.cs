using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Admin.History;
using static Rtc.Web.Pages.Admin.Forms.FormValues;

namespace Rtc.Web.Pages.Admin.WhatsNew;

public sealed class ItemModel( RtcDbContext db, TimeProvider time, MediaLibrary media ) : PageModel
{
	[EditsTable( nameof( Update ) )]
	public sealed class UpdateInput
	{
		public const string ShowUntilRule = "Enter a date on or after Show From, or leave it blank to keep showing it.";

		[Required, StringLength( 150 ), Rule( "Enter 1 to 150 characters." )]
		public string Title { get; set; } = "";

		[StringLength( 60 ), Rule( "Use 60 characters or fewer, or leave it blank." )]
		public string? Label { get; set; }

		[StringLength( 10000 ), Rule( StaffText.Rule ), Display( Name = "Text" ), Markdown]
		public string? Body { get; set; }

		[Rule( "Enter a date, or leave it blank to show it now." ), Display( Name = "Show From" )]
		public DateOnly? ShowFrom { get; set; }

		[Rule( ShowUntilRule ), Display( Name = "Show Until" )]
		public DateOnly? ShowUntil { get; set; }

		[Rule( PhotoLists.ImageRule ), Display( Name = "Images" )]
		public List<int> ImageIds { get; set; } = [];

		[Rule( FlyerRule ), Display( Name = "Image Shown As" )]
		public UpdateImageStyle ImageShownAs { get; set; }

		[Range( 0, 100 ), Rule( "Pick where the Thumbnail's crop sits." ), Display( Name = "Thumbnail Crop" )]
		public int ImageFocus { get; set; } = 50;

		[Range( 10, 100 ), Rule( "Enter a whole number from 10 to 100, or leave it blank." ), Display( Name = "Flyer Show %" )]
		public int? FlyerShowPercent { get; set; }
	}

	public const string FlyerRule = "Add an image to show it as a Flyer, or pick Thumbnail.";

	public sealed record PreviewRequest( string? Text );

	[BindProperty( SupportsGet = true )]
	public int? Id { get; set; }

	[BindProperty]
	public UpdateInput Input { get; set; } = new();

	/// <summary>Where a new or expired update goes once its dates keep it from expiring: an update's id, or <see cref="UpdateOrder.First"/>.</summary>
	[BindProperty, Display( Name = "Show After" )]
	public int ShowAfter { get; set; } = UpdateOrder.First;

	/// <summary>The update is new or expired, so the form offers Show After.</summary>
	public bool Placing { get; private set; }

	public IReadOnlyList<SelectListItem> ShowAfterChoices { get; private set; } = [];

	private List<Update> current = [];

	public IReadOnlyList<DataValues.Value> Values { get; private set; } = [];

	public PhotoLists.Field Images { get; private set; } = null!;

	public StaffText.Result Preview { get; private set; } = new( "", [] );

	public UpdatePreview Section { get; private set; } = null!;

	/// <summary>The saved update; null when adding.</summary>
	public Update? Current { get; private set; }

	public const string EditHeading = "Edit Update";

	public string Heading => Id is null ? "Add Update" : EditHeading;

	/// <summary>The update's title once it has one, so the crumb names it.</summary>
	public string CrumbTitle => string.IsNullOrWhiteSpace( Input.Title ) ? Heading : Input.Title.Trim();

	public string HandlerUrl( IUrlHelper url, string handler ) => UpdateLinks.HandlerUrl( url, "/Admin/WhatsNew/Item", Id, handler );

	public async Task<IActionResult> OnGetAsync()
	{
		var update = await LoadAsync();

		if ( Id is not null && update is null ) return NotFound();

		if ( update?.EventOccurrenceId is not null ) return RedirectToPage( "/Admin/WhatsNew/Event", new { site = AdminSite.Club, id = Id } );

		if ( update is not null )
		{
			Input = new UpdateInput
			{
				Title = update.Title,
				Label = update.Label,
				Body = update.Body,
				ShowFrom = update.ShowFrom,
				ShowUntil = update.ShowUntil,
				ImageIds = await PhotoLists.ImageIdsAsync( db, Owner ),
				ImageShownAs = update.ImageShownAs,
				ImageFocus = update.ImageFocus,
				FlyerShowPercent = update.FlyerShowPercent
			};
		}

		Preview = Render( Input.Body );
		Section = await SectionAsync();
		Images = await LoadImagesAsync();

		return Page();
	}

	public async Task<IActionResult> OnPostAsync()
	{
		var update = await LoadAsync();

		if ( Id is not null && update is null || update?.EventOccurrenceId is not null ) return NotFound();

		var body = Text( Input.Body );
		Preview = Render( body );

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
			AddError( nameof( Input.ImageShownAs ), FlyerRule );
		}
		else if ( Input.ImageShownAs == UpdateImageStyle.FlyerLink )
		{
			AddError( nameof( Input.ImageShownAs ), "Pick Thumbnail or Flyer." );
		}

		if ( Input.ShowFrom > Input.ShowUntil )
		{
			AddError( nameof( Input.ShowUntil ), UpdateInput.ShowUntilRule );
		}

		if ( !ModelState.IsValid )
		{
			Section = await SectionAsync();
			Images = await LoadImagesAsync();
			return Page();
		}

		var adding = update is null;

		if ( update is null )
		{
			update = new Update { Title = "", Sort = await UpdatePreview.NextSortAsync( db ) };
			db.Updates.Add( update );
		}

		update.Title = Input.Title.Trim();
		update.Label = Text( Input.Label );
		update.Body = body;
		update.ShowFrom = Input.ShowFrom;
		update.ShowUntil = Input.ShowUntil;
		update.ImageShownAs = Input.ImageShownAs;
		update.ImageFocus = Input.ImageFocus;
		update.FlyerShowPercent = Input.FlyerShowPercent;

		if ( Placing && !UpdateOrder.IsExpired( update.ShowUntil, ClubTime.Today( time ) ) )
		{
			UpdateOrder.Place( current, update, ShowAfter );
		}

		var changedBy = User.FindFirstValue( ClaimTypes.Email )!;
		var changedAt = ClubTime.Now( time );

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

			if ( !fieldsChanged && !imagesChanged )
			{
				TempData[ "Message" ] = ContentHistoryWriter.NothingChanged;
				return RedirectToPage( "/Admin/WhatsNew/Index", new { site = AdminSite.Club } );
			}
		}

		await db.SaveChangesAsync();

		TempData[ "Message" ] = adding ? $"Added {update.Title}." : $"Saved {update.Title}.";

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

	/// <summary>The update's image list; one being added owns none yet.</summary>
	private PhotoLists.Owner Owner => new( PhotoList.Update, UpdateId: Current?.Id ?? 0 );

	private Task<PhotoLists.Field> LoadImagesAsync() =>
		PhotoLists.LoadFieldAsync( media, Owner, $"{nameof( Input )}.{nameof( Input.ImageIds )}", Input.ImageIds );

	private void AddError( string property, string message ) =>
		ModelState.AddModelError( $"{nameof( Input )}.{property}", message );

	private StaffText.Result Render( string? body ) =>
		UpdateText.Render( body, DataValues.ByName( Values ), preview: true, Request.PathBase );

	private async Task<UpdatePreview> SectionAsync() => await UpdatePreview.BuildAsync( db, time, Values, Request.PathBase, new Update
	{
		Id = Current?.Id ?? 0,
		Title = Input.Title?.Trim() ?? "",
		Label = Text( Input.Label ),
		Body = Text( Input.Body ),
		ShowFrom = Input.ShowFrom,
		ShowUntil = Input.ShowUntil,
		IsFeatured = Current?.IsFeatured ?? false,
		FeatureFigure = Current?.FeatureFigure,
		FeatureFigureNote = Current?.FeatureFigureNote,
		ShowAsBanner = Current?.ShowAsBanner ?? false,
		BannerText = Current?.BannerText,
		BannerLinkText = Current?.BannerLinkText,
		BannerLinkUrl = Current?.BannerLinkUrl,
		ImageShownAs = Input.ImageShownAs,
		ImageFocus = Input.ImageFocus,
		FlyerShowPercent = Input.FlyerShowPercent,
		Sort = Placing && !UpdateOrder.IsExpired( Input.ShowUntil, ClubTime.Today( time ) )
			? UpdateOrder.PreviewSort( current, ShowAfter )
			: Current?.Sort ?? await UpdatePreview.NextSortAsync( db )
	}, Input.ImageIds );

	/// <returns>The tracked update in the route, with the values and Show After choices the form shows loaded; null when adding or not found.</returns>
	private async Task<Update?> LoadAsync()
	{
		var today = ClubTime.Today( time );
		Values = await DataValues.LoadAsync( db );
		Current = Id is null ? null : await db.Updates.SingleOrDefaultAsync( u => u.Id == Id && !u.IsDeleted );
		current = await UpdateOrder.CurrentAsync( db, today );
		Placing = Current is null || UpdateOrder.IsExpired( Current.ShowUntil, today );
		ShowAfterChoices = UpdateOrder.Choices( current, Current?.Id );

		return Current;
	}
}
