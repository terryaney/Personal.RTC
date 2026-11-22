using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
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

		[StringLength( 500 ), Rule( MediaLibrary.PickRule ), Display( Name = "Image" )]
		public string? ImagePath { get; set; }
	}

	public sealed record PreviewRequest( string? Text );

	[BindProperty( SupportsGet = true )]
	public int? Id { get; set; }

	[BindProperty]
	public UpdateInput Input { get; set; } = new();

	public IReadOnlyList<DataValues.Value> Values { get; private set; } = [];

	public MediaLibrary.PickerList Images { get; private set; } = new( [], false );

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
				ImagePath = update.ImagePath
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

		if ( Id is not null && update is null || update?.EventOccurrenceId is not null ) return NotFound();

		var body = Text( Input.Body );
		Preview = Render( body );

		if ( Preview.Blocks )
		{
			AddError( nameof( Input.Body ), StaffText.Rule );
		}

		if ( Text( Input.ImagePath ) is { } image && !await media.ExistsAsync( image ) )
		{
			AddError( nameof( Input.ImagePath ), MediaLibrary.PickRule );
		}

		if ( Input.ShowFrom > Input.ShowUntil )
		{
			AddError( nameof( Input.ShowUntil ), UpdateInput.ShowUntilRule );
		}

		if ( !ModelState.IsValid )
		{
			Section = await SectionAsync();
			Images = await media.PickerAsync( Text( Input.ImagePath ) );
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
		update.ImagePath = Text( Input.ImagePath );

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

		TempData[ "Message" ] = adding ? $"Added {update.Title}." : $"Saved {update.Title}.";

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
		ImagePath = Text( Input.ImagePath ),
		Sort = Current?.Sort ?? await UpdatePreview.NextSortAsync( db )
	} );

	/// <returns>The tracked update in the route, with the values the form shows loaded; null when adding or not found.</returns>
	private async Task<Update?> LoadAsync()
	{
		Values = await DataValues.LoadAsync( db );

		return Current = Id is null ? null : await db.Updates.SingleOrDefaultAsync( u => u.Id == Id && !u.IsDeleted );
	}
}
