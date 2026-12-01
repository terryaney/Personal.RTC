using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Admin.History;
using static Rtc.Web.Pages.Admin.Forms.FormValues;

namespace Rtc.Web.Pages.Admin.Events;

/// <summary>An event: a one-time event edits its one occurrence on the same form; a recurring event lists its occurrences.</summary>
public sealed partial class ItemModel( RtcDbContext db, TimeProvider time, MediaLibrary media, BrochureDrafts drafts ) : PageModel
{
	[EditsTable( nameof( Event ) )]
	public sealed class EventInput
	{
		public const string WhereRule = "Pick a site or type a location, not both; or leave both blank.";
		public const string SlugRule = "Use 1 to 80 lowercase letters, numbers and dashes (like adult-doubles-tournament), not used by another event, even a deleted one.";

		[Required, StringLength( 150 ), Rule( "Enter 1 to 150 characters." )]
		public string Title { get; set; } = "";

		/// <summary>Only when adding; a saved event's slug never changes.</summary>
		[Rule( SlugRule ), Display( Name = "URL" )]
		public string? Slug { get; set; }

		[StringLength( 100 ), Rule( "Use 100 characters or fewer, or leave it blank." ), Display( Name = "Who" )]
		public string? Who { get; set; }

		[Rule( WhereRule ), Display( Name = "Site" ), EditsColumn( nameof( Event.SiteId ) )]
		public int? SiteId { get; set; }

		[StringLength( 150 ), Rule( WhereRule ), Display( Name = "Other Location" ), EditsColumn( nameof( Event.LocationText ) )]
		public string? LocationText { get; set; }

		public EventTheme Theme { get; set; }
	}

	/// <param name="When">"Jun 19-21, 2026"; empty with no date.</param>
	/// <param name="Promotions">How many What's New promotions it has, removed with it.</param>
	public sealed record OccurrenceRow( int Id, string When, string? Cost, DateOnly? EntryDeadline, bool HasEnded, int Promotions );

	public sealed record PreviewRequest( string? Text );

	public const string AddOneTimeHeading = "Add One-Time Event";
	public const string AddRecurringHeading = "Add Recurring Event";
	public const string EditHeading = "Edit Event";

	[BindProperty( SupportsGet = true )]
	public int? Id { get; set; }

	/// <summary>When adding, from the list's Add Recurring Event; a saved event's kind comes from the event.</summary>
	[BindProperty( SupportsGet = true )]
	public bool Recurring { get; set; }

	[BindProperty]
	public EventInput Input { get; set; } = new();

	/// <summary>A one-time event's occurrence; unused for a recurring event.</summary>
	// Unnamed, a recurring event's post (no Occurrence fields) binds at the empty prefix and its Required errors escape OnPostAsync's removal.
	[BindProperty( Name = OccurrenceForm.Prefix )]
	public OccurrenceInput Occurrence { get; set; } = new();

	public IReadOnlyList<DataValues.Value> Values { get; private set; } = [];

	public IReadOnlyList<OccurrenceForm.Option> Sites { get; private set; } = [];

	public OccurrenceForm Form { get; private set; } = null!;

	/// <summary>A recurring event's occurrences, newest first.</summary>
	public IReadOnlyList<OccurrenceRow> Occurrences { get; private set; } = [];

	/// <summary>The saved event with its occurrences; null when adding.</summary>
	public Event? Current { get; private set; }

	/// <summary>A saved one-time event's occurrence, whose Gallery the page bar opens; null otherwise.</summary>
	public EventOccurrence? GalleryOccurrence { get; private set; }

	/// <summary>How many images <see cref="GalleryOccurrence"/>'s gallery holds.</summary>
	public int GalleryCount { get; private set; }

	/// <summary>The public page the footer's View Site Page opens; null with none.</summary>
	public string? PublicPageUrl { get; private set; }

	public bool IsRecurring => Current?.IsRecurring ?? Recurring;

	public string Heading => Id is not null ? EditHeading : IsRecurring ? AddRecurringHeading : AddOneTimeHeading;

	/// <summary>The event's title once it has one, so the crumb names it.</summary>
	public string CrumbTitle => string.IsNullOrWhiteSpace( Input.Title ) ? Heading : Input.Title.Trim();

	/// <summary>The public page's path before the slug, e.g. "/rtc/events/".</summary>
	public string PublicPathPrefix => $"{Request.PathBase}/events/";

	public string HandlerUrl( IUrlHelper url, string handler ) =>
		Id is null
			? url.Page( "/Admin/Events/Item", handler, new { site = AdminSite.Club } )!
			: url.Page( "/Admin/Events/Item", handler, new { site = AdminSite.Club, id = Id } )!;

	public async Task<IActionResult> OnGetAsync()
	{
		var linked = await LoadAsync();

		if ( Id is not null && linked is null ) return NotFound();

		if ( linked is not null )
		{
			Input = new EventInput { Title = linked.Title, Who = linked.Who, SiteId = linked.SiteId, LocationText = linked.LocationText, Theme = linked.Theme };

			if ( !linked.IsRecurring && linked.Occurrences.FirstOrDefault() is { } only )
			{
				Occurrence = OccurrenceInput.From( only );
			}
		}

		await LoadFormAsync();
		Occurrence.Crop = Form.Thumbnail.Picked?.Focus;

		return Page();
	}

	public async Task<IActionResult> OnPostAsync()
	{
		var linked = await LoadAsync();

		if ( Id is not null && linked is null ) return NotFound();

		var locationText = Text( Input.LocationText );
		var slug = Input.Slug?.Trim() ?? "";
		await LoadFormAsync();

		if ( linked is null && ( slug.Length is 0 or > 80 || !SlugPattern().IsMatch( slug ) || await db.Events.AnyAsync( e => e.Slug == slug ) ) )
		{
			AddError( nameof( Input.Slug ), EventInput.SlugRule );
		}

		if ( Input.SiteId is not null && locationText is not null )
		{
			AddError( nameof( Input.LocationText ), EventInput.WhereRule );
		}

		if ( Input.SiteId is { } siteId && Sites.All( s => s.Id != siteId ) )
		{
			AddError( nameof( Input.SiteId ), EventInput.WhereRule );
		}

		if ( IsRecurring )
		{
			foreach ( var key in ModelState.Keys.Where( k => k.StartsWith( $"{OccurrenceForm.Prefix}.", StringComparison.Ordinal ) ).ToList() )
			{
				ModelState.Remove( key );
			}
		}
		else
		{
			await Occurrence.ValidateAsync( ModelState, Form, media );
		}

		if ( !ModelState.IsValid ) return Page();

		var adding = linked is null;

		if ( linked is null )
		{
			linked = new Event { Title = "", Slug = slug, IsRecurring = Recurring };
			db.Events.Add( linked );
		}

		linked.Title = Input.Title.Trim();
		linked.Who = Text( Input.Who );
		linked.SiteId = Input.SiteId;
		linked.LocationText = locationText;
		linked.Theme = Input.Theme;

		var occurrence = linked.IsRecurring ? null : linked.Occurrences.FirstOrDefault();
		var addingOccurrence = !linked.IsRecurring && occurrence is null;

		if ( !linked.IsRecurring )
		{
			occurrence ??= new EventOccurrence { Event = linked };
			Occurrence.ApplyTo( occurrence );

			if ( addingOccurrence )
			{
				linked.Occurrences.Add( occurrence );
			}
		}

		var changedBy = User.FindFirstValue( ClaimTypes.Email )!;
		var now = ClubTime.Now( time );
		var cropped = occurrence is null ? null : await Media.MediaCrop.SetAsync( db, Occurrence.ImageId, Occurrence.Crop, changedBy, now );
		var changed = cropped is not null;

		if ( adding || addingOccurrence )
		{
			await db.SaveChangesAsync();
		}

		if ( adding )
		{
			ContentHistoryWriter.AddCreated( db, linked, IndexModel.Title, linked.Title, changedBy, now );
		}
		else
		{
			changed |= ContentHistoryWriter.AddChanges( db, linked, IndexModel.Title, linked.Title, changedBy, now );
		}

		if ( occurrence is not null )
		{
			var name = OccurrenceName( linked, occurrence );

			if ( addingOccurrence )
			{
				ContentHistoryWriter.AddCreated( db, occurrence, IndexModel.Title, name, changedBy, now );
			}
			else
			{
				changed |= ContentHistoryWriter.AddChanges( db, occurrence, IndexModel.Title, name, changedBy, now );
			}
		}

		if ( !adding && !addingOccurrence && !changed )
		{
			TempData[ "Message" ] = ContentHistoryWriter.NothingChanged;
			return RedirectToPage( "/Admin/Events/Index", new { site = AdminSite.Club } );
		}

		await db.SaveChangesAsync();

		if ( cropped is { } croppedId )
		{
			await drafts.SyncMediaFilesAsync( [ croppedId ] );
		}

		if ( adding && linked.IsRecurring )
		{
			TempData[ "Message" ] = $"Added {linked.Title}. Add its first occurrence.";
			return RedirectToPage( "/Admin/Events/Item", new { site = AdminSite.Club, id = linked.Id } );
		}

		TempData[ "Message" ] = adding ? $"Added {linked.Title}." : $"Saved {linked.Title}.";

		return RedirectToPage( "/Admin/Events/Index", new { site = AdminSite.Club } );
	}

	public async Task<IActionResult> OnPostDeleteOccurrenceAsync( int occurrenceId )
	{
		if ( await LoadAsync() is not { IsRecurring: true } linked || linked.Occurrences.SingleOrDefault( o => o.Id == occurrenceId ) is not { } occurrence ) return NotFound();

		var changedBy = User.FindFirstValue( ClaimTypes.Email )!;
		var now = ClubTime.Now( time );
		var name = OccurrenceName( linked, occurrence );

		occurrence.IsDeleted = true;
		ContentHistoryWriter.AddChanges( db, occurrence, IndexModel.Title, name, changedBy, now, HistoryAction.Deleted );
		var removed = await EventPromotions.RemoveAsync( db, EventPromotions.Listed( db ).Where( u => u.EventOccurrenceId == occurrenceId ), changedBy, now );
		await db.SaveChangesAsync();

		TempData[ "Message" ] = $"Deleted {name}{EventPromotions.Removed( removed )}. View History can restore it.";

		return RedirectToPage( new { site = AdminSite.Club, id = linked.Id } );
	}

	/// <returns>The confirm text for deleting the occurrence <paramref name="row"/> of <paramref name="title"/>.</returns>
	public static string DeleteOccurrenceConfirm( string title, OccurrenceRow row ) =>
		$"{( row.When == "" ? $"This {title} occurrence" : $"{title} · {row.When}" )} will no longer be listed. View History can restore it.{EventPromotions.Warning( row.Promotions )}";

	public async Task<IActionResult> OnPostPreviewAsync( [FromBody] PreviewRequest request )
	{
		Values = await DataValues.LoadAsync( db );
		var result = Render( request.Text );

		return new JsonResult( new { html = result.Html, problems = result.Problems.Select( p => new { message = p.Message, blocks = p.Blocks } ) } );
	}

	/// <returns>"Adult Doubles Tournament · Aug 7-9, 2026", History's name for an occurrence.</returns>
	public static string OccurrenceName( Event linked, EventOccurrence occurrence ) =>
		EventDates.Text( occurrence.FirstDate, occurrence.LastDate ) is { Length: > 0 } dates ? $"{linked.Title} · {dates}" : linked.Title;

	private void AddError( string property, string message ) =>
		ModelState.AddModelError( $"{nameof( Input )}.{property}", message );

	[GeneratedRegex( @"^[a-z0-9]+(-[a-z0-9]+)*$" )]
	private static partial Regex SlugPattern();

	private StaffText.Result Render( string? body ) =>
		StaffText.Render( body, DataValues.ByName( Values ), preview: true, Request.PathBase );

	private async Task LoadFormAsync()
	{
		var occurrenceId = Current?.Occurrences.FirstOrDefault()?.Id;
		Form = new( await Occurrence.EntryFormPickerAsync( db, Url, occurrenceId ), await Occurrence.ThumbnailPickerAsync( media, occurrenceId ), Render( Text( Occurrence.Body ) ), Render( Text( Occurrence.ClosingSummary ) ) );
		ViewData[ OccurrenceForm.ViewDataKey ] = Form;
	}

	/// <returns>The tracked event in the route with its occurrences, the values, site options and occurrence rows loaded; null when adding or not found.</returns>
	private async Task<Event?> LoadAsync()
	{
		Values = await DataValues.LoadAsync( db );
		Sites = await db.Sites.AsNoTracking().OrderBy( s => s.Id ).Select( s => new OccurrenceForm.Option( s.Id, s.Name ) ).ToListAsync();
		Current = Id is null ? null : await db.Events.Include( e => e.Occurrences.Where( o => !o.IsDeleted ) ).SingleOrDefaultAsync( e => e.Id == Id && !e.IsDeleted );
		GalleryOccurrence = Current is { IsRecurring: false } ? Current.Occurrences.FirstOrDefault() : null;

		if ( GalleryOccurrence is not null )
		{
			GalleryCount = await GalleryModel.CountAsync( db, GalleryOccurrence.Id );
		}

		if ( Current is { IsRecurring: true } )
		{
			var today = ClubTime.Today( time );
			var promoted = await EventPromotions.Listed( db ).Where( u => u.EventOccurrence!.EventId == Id ).Select( u => u.EventOccurrenceId!.Value ).ToListAsync();
			Occurrences =
			[
				.. Current.Occurrences
					.OrderByDescending( o => o.FirstDate?.DayNumber ?? int.MaxValue ).ThenByDescending( o => o.Id )
					.Select( o => new OccurrenceRow( o.Id, EventDates.Text( o.FirstDate, o.LastDate ), o.CostText, o.EntryDeadline, EventDates.HasEnded( o.FirstDate, o.LastDate, today ), promoted.Count( p => p == o.Id ) ) )
			];
		}

		PublicPageUrl = Current is null ? null : await PublicPage.EventAsync( db, Current.Id );

		return Current;
	}
}
