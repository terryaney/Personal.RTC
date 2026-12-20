using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Events;
using Rtc.Web.Pages.Home;
using Rtc.Web.Pages.Shared;
using static Rtc.Web.Pages.Admin.Forms.FormValues;

namespace Rtc.Web.Pages.Admin.Events;

/// <summary>One occurrence of an event; a new one starts with the previous occurrence's text and times.</summary>
public sealed class OccurrenceModel( RtcDbContext db, MediaLibrary media, BrochureDrafts drafts, SiteValuesCache valuesCache, TimeProvider time ) : PageModel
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

	public SitePreview SitePreview( IUrlHelper url ) => new( "Event Preview", HandlerUrl( url, "SitePreview" ), Post: true, Choices: OccurrencePreview.Choices );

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
		var cropped = await Media.MediaCrop.SetAsync( db, Occurrence.ImageId, Occurrence.Crop );

		if ( adding )
		{
			await db.SaveChangesAsync();
		}
		else if ( !SaveChanges.Any( db ) && cropped is null )
		{
			TempData[ "Message" ] = SaveChanges.NothingChanged;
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

	public async Task<IActionResult> OnPostSitePreviewAsync( [FromQuery] OccurrencePreview.View view = OccurrencePreview.View.Details )
	{
		if ( !await LoadAsync() ) return NotFound();
		if ( Occurrence.FirstDate is not { } first ) return SitePreviewDocument.Nothing( this, "Enter the First Day to preview this occurrence." );

		var edited = new EventOccurrence { Id = Current?.Id ?? 0, EventId = EventId };
		Occurrence.ApplyTo( edited );
		edited.Image = Occurrence.ImageId is { } imageId ? await db.MediaFiles.AsNoTracking().SingleOrDefaultAsync( m => m.Id == imageId ) : null;
		edited.EntryFormDocument = Occurrence.EntryFormDocumentId is { } documentId ? await db.Documents.AsNoTracking().SingleOrDefaultAsync( d => d.Id == documentId ) : null;

		if ( edited.Image is not null && PhotoFocus.IsStep( Occurrence.Crop ) )
		{
			edited.Image.Focus = Occurrence.Crop;
		}

		var last = edited.LastDate is { } end && end >= first ? end : first;
		var before = first > DateOnly.MinValue ? first.AddDays( -1 ) : first;
		var after = last < DateOnly.MaxValue ? last.AddDays( 1 ) : last;
		var today = view switch
		{
			OccurrencePreview.View.ComingUp or OccurrencePreview.View.Tomorrow or OccurrencePreview.View.ThisWeek => before,
			OccurrencePreview.View.Today or OccurrencePreview.View.HavingABlast => first,
			OccurrencePreview.View.EarlierThisYear or OccurrencePreview.View.HadABlast => after,
			OccurrencePreview.View.Details when edited.ClosingSummary is not null => after,
			_ => ClubTime.Today( time )
		};
		var values = valuesCache.Get( db );
		string pathBase = Request.PathBase;
		var dates = await EventList.LoadAsync( db, values, pathBase, today, edited, showEditedGallery: view != OccurrencePreview.View.Today );
		var date = dates.Single( d => d.Occurrence == edited );
		if ( view == OccurrencePreview.View.HavingABlast && date.Photos.Count == 0 )
		{
			return SitePreviewDocument.Nothing( this, "Add a gallery photo to preview We're Having a Blast!" );
		}
		if ( view == OccurrencePreview.View.HadABlast && date.Photos.Count == 0 && date.SummaryHtml.Length == 0 )
		{
			return SitePreviewDocument.Nothing( this, "Add gallery photos or enter a closing summary to preview We Had a Blast!" );
		}

		object content = view switch
		{
			OccurrencePreview.View.ComingUp => new[] { EventTile.For( date, today ) },
			OccurrencePreview.View.EarlierThisYear => new[] { EventAlbum.For( date, Random.Shared ) },
			OccurrencePreview.View.ThisWeek => new ThisWeek.Day( first, false, [ ThisWeek.EventItem( date ) ] ),
			OccurrencePreview.View.Tomorrow => ThisWeek.TomorrowOf( date, today ),
			OccurrencePreview.View.Today or OccurrencePreview.View.HavingABlast => ThisWeek.TodayOf( date, today ),
			OccurrencePreview.View.HadABlast => ThisWeek.RecapOf( date ),
			_ => EventBand.ForEvent( date, today )
		};
		var detailsText = view == OccurrencePreview.View.Details && date.SummaryHtml.Length == 0
			? StaffText.Render( edited.Body, values.Texts( date.Event.Site?.Code ), false, pathBase ).Html : "";
		return SitePreviewDocument.Result( this, "/Pages/Admin/Events/_OccurrencePreview.cshtml", new OccurrencePreview( view, date, content, detailsText ) );
	}

	private StaffText.Result Render( string? body ) =>
		StaffText.Render( body, DataValues.ByName( Values ), preview: true, Request.PathBase );

	private async Task LoadFormAsync()
	{
		Form = new( await Occurrence.EntryFormPickerAsync( db, Url, Id ), await Occurrence.ThumbnailPickerAsync( media, Id ), Render( Text( Occurrence.Body ) ), Render( Text( Occurrence.ClosingSummary ) ), Event );
		ViewData[ OccurrenceForm.ViewDataKey ] = Form;
	}

	/// <returns>False when the route's event isn't found or the occurrence isn't one of its own.</returns>
	private async Task<bool> LoadAsync()
	{
		Values = await DataValues.LoadAsync( db );

		if ( await db.Events.Include( e => e.Occurrences ).SingleOrDefaultAsync( e => e.Id == EventId && !e.IsDeleted ) is not { } linked ) return false;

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
