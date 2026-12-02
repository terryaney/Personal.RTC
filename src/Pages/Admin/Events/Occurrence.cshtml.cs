using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.History;
using static Rtc.Web.Pages.Admin.Forms.FormValues;

namespace Rtc.Web.Pages.Admin.Events;

/// <summary>One occurrence of a recurring event; a new one starts with the previous occurrence's text and times.</summary>
public sealed class OccurrenceModel( RtcDbContext db, TimeProvider time, MediaLibrary media, BrochureDrafts drafts ) : PageModel
{
	public sealed record PreviewRequest( string? Text );

	public const string AddHeading = "Add Occurrence";
	public const string EditHeading = "Edit Occurrence";

	[BindProperty( SupportsGet = true )]
	public int EventId { get; set; }

	[BindProperty( SupportsGet = true )]
	public int? Id { get; set; }

	[BindProperty]
	public OccurrenceInput Occurrence { get; set; } = new();

	public IReadOnlyList<DataValues.Value> Values { get; private set; } = [];

	public OccurrenceForm Form { get; private set; } = null!;

	public Event Event { get; private set; } = null!;

	/// <summary>The saved occurrence; null when adding.</summary>
	public EventOccurrence? Current { get; private set; }

	/// <summary>How many images the saved occurrence's gallery holds.</summary>
	public int GalleryCount { get; private set; }

	/// <summary>The public page the footer's View Site Page opens; null with none.</summary>
	public string? PublicPageUrl { get; private set; }

	public string Heading => Id is null ? AddHeading : EditHeading;

	/// <summary>The saved occurrence's year, so the crumb names it.</summary>
	public string CrumbTitle => Current?.FirstDate is { } first ? $"{first.Year}" : Heading;

	public string EventUrl( IUrlHelper url ) => url.Page( "/Admin/Events/Item", new { site = AdminSite.Club, id = EventId } )!;

	public string HandlerUrl( IUrlHelper url, string handler ) =>
		Id is null
			? url.Page( "/Admin/Events/Occurrence", handler, new { site = AdminSite.Club, eventId = EventId } )!
			: url.Page( "/Admin/Events/Occurrence", handler, new { site = AdminSite.Club, eventId = EventId, id = Id } )!;

	public async Task<IActionResult> OnGetAsync()
	{
		if ( !await LoadAsync() ) return NotFound();

		var previous = Event.Occurrences.OrderByDescending( o => o.FirstDate?.DayNumber ?? 0 ).ThenByDescending( o => o.Id ).FirstOrDefault();
		Occurrence = Current is not null
			? OccurrenceInput.From( Current )
			: new OccurrenceInput { Body = previous?.Body, StartTime = previous?.StartTime, EndTime = previous?.EndTime };

		await LoadFormAsync();
		Occurrence.Crop = Form.Thumbnail.Picked?.Focus;

		return Page();
	}

	public async Task<IActionResult> OnPostAsync()
	{
		if ( !await LoadAsync() ) return NotFound();

		await LoadFormAsync();
		await Occurrence.ValidateAsync( ModelState, Form, media );

		if ( !ModelState.IsValid ) return Page();

		var adding = Current is null;
		var occurrence = Current ?? new EventOccurrence { Event = Event };
		Occurrence.ApplyTo( occurrence );

		if ( adding )
		{
			db.EventOccurrences.Add( occurrence );
		}

		var name = ItemModel.OccurrenceName( Event, occurrence );
		var changedBy = User.FindFirstValue( ClaimTypes.Email )!;
		var cropped = await Media.MediaCrop.SetAsync( db, Occurrence.ImageId, Occurrence.Crop, changedBy, ClubTime.Now( time ) );

		if ( adding )
		{
			await db.SaveChangesAsync();
			ContentHistoryWriter.AddCreated( db, occurrence, IndexModel.Title, name, changedBy, ClubTime.Now( time ) );
		}
		else if ( !ContentHistoryWriter.AddChanges( db, occurrence, IndexModel.Title, name, changedBy, ClubTime.Now( time ) ) && cropped is null )
		{
			TempData[ "Message" ] = ContentHistoryWriter.NothingChanged;
			return Redirect( EventUrl( Url ) );
		}

		await db.SaveChangesAsync();

		if ( cropped is { } croppedId )
		{
			await drafts.SyncMediaFilesAsync( [ croppedId ] );
		}

		TempData[ "Message" ] = adding ? $"Added {name}." : $"Saved {name}.";

		return Redirect( EventUrl( Url ) );
	}

	public async Task<IActionResult> OnPostPreviewAsync( [FromBody] PreviewRequest request )
	{
		Values = await DataValues.LoadAsync( db );
		var result = Render( request.Text );

		return new JsonResult( new { html = result.Html, problems = result.Problems.Select( p => new { message = p.Message, blocks = p.Blocks } ) } );
	}

	private StaffText.Result Render( string? body ) =>
		StaffText.Render( body, DataValues.ByName( Values ), preview: true, Request.PathBase );

	private async Task LoadFormAsync()
	{
		Form = new( await Occurrence.EntryFormPickerAsync( db, Url, Id ), await Occurrence.ThumbnailPickerAsync( media, Id ), Render( Text( Occurrence.Body ) ), Render( Text( Occurrence.ClosingSummary ) ) );
		ViewData[ OccurrenceForm.ViewDataKey ] = Form;
	}

	/// <returns>False when the route's event isn't a recurring event or the occurrence isn't one of its own.</returns>
	private async Task<bool> LoadAsync()
	{
		Values = await DataValues.LoadAsync( db );

		if ( await db.Events.Include( e => e.Occurrences.Where( o => !o.IsDeleted ) ).SingleOrDefaultAsync( e => e.Id == EventId && e.IsRecurring && !e.IsDeleted ) is not { } linked ) return false;

		Event = linked;
		Current = Id is null ? null : linked.Occurrences.SingleOrDefault( o => o.Id == Id );
		PublicPageUrl = await PublicPage.EventAsync( db, EventId, Current?.Id );

		if ( Current is not null )
		{
			GalleryCount = await GalleryModel.CountAsync( db, Current.Id );
		}

		return Id is null || Current is not null;
	}
}
