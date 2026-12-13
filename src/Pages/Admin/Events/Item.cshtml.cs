using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Forms;
using static Rtc.Web.Pages.Admin.Forms.FormValues;

namespace Rtc.Web.Pages.Admin.Events;

/// <summary>An event and the list of its occurrences.</summary>
public sealed partial class ItemModel( RtcDbContext db, TimeProvider time, BrochureDrafts drafts, MediaUploads uploads ) : PageModel
{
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

		[Rule( WhereRule ), Display( Name = "Site" )]
		public int? SiteId { get; set; }

		[StringLength( 150 ), Rule( WhereRule ), Display( Name = "Other Location" )]
		public string? LocationText { get; set; }

		public EventTheme Theme { get; set; }
	}

	/// <param name="When">"Jun 19-21, 2026"; empty with no date.</param>
	/// <param name="Promotions">How many What's New promotions it has, removed with it.</param>
	public sealed record OccurrenceRow( int Id, string When, string? Cost, DateOnly? EntryDeadline, bool HasEnded, int Promotions );

	public const string AddHeading = "Add Event";
	public const string EditHeading = "Edit Event";

	[BindProperty( SupportsGet = true )]
	public int? Id { get; set; }

	[BindProperty]
	public EventInput Input { get; set; } = new();

	public IReadOnlyList<OccurrenceForm.Option> Sites { get; private set; } = [];

	/// <summary>The event's occurrences, newest first.</summary>
	public IReadOnlyList<OccurrenceRow> Occurrences { get; private set; } = [];

	/// <summary>The saved event with its occurrences; null when adding.</summary>
	public Event? Current { get; private set; }

	/// <summary>The public page the footer's View Site Page opens; null with none.</summary>
	public string? PublicPageUrl { get; private set; }

	public string Heading => Id is not null ? EditHeading : AddHeading;

	/// <summary>The event's title once it has one, so the crumb names it.</summary>
	public string CrumbTitle => string.IsNullOrWhiteSpace( Input.Title ) ? Heading : Input.Title.Trim();

	/// <summary>The public page's path before the slug, e.g. "/rtc/events/".</summary>
	public string PublicPathPrefix => $"{Request.PathBase}/events/";

	public async Task<IActionResult> OnGetAsync()
	{
		var linked = await LoadAsync();

		if ( Id is not null && linked is null ) return NotFound();

		if ( linked is not null )
		{
			Input = new EventInput { Title = linked.Title, Who = linked.Who, SiteId = linked.SiteId, LocationText = linked.LocationText, Theme = linked.Theme };
		}

		return Page();
	}

	public async Task<IActionResult> OnPostAsync()
	{
		var linked = await LoadAsync();

		if ( Id is not null && linked is null ) return NotFound();

		var locationText = Text( Input.LocationText );
		var slug = Input.Slug?.Trim() ?? "";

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

		if ( !ModelState.IsValid ) return Page();

		var adding = linked is null;

		if ( linked is null )
		{
			linked = new Event { Title = "", Slug = slug };
			db.Events.Add( linked );
		}

		linked.Title = Input.Title.Trim();
		linked.Who = Text( Input.Who );
		linked.SiteId = Input.SiteId;
		linked.LocationText = locationText;
		linked.Theme = Input.Theme;

		if ( !adding && !SaveChanges.Any( db ) )
		{
			TempData[ "Message" ] = SaveChanges.NothingChanged;
			return RedirectToPage( "/Admin/Events/Index", new { site = AdminSite.Club } );
		}

		await db.SaveChangesAsync();

		if ( adding )
		{
			TempData[ "Message" ] = $"Added {linked.Title}. Add its first occurrence.";
			return RedirectToPage( "/Admin/Events/Occurrence", new { site = AdminSite.Club, eventId = linked.Id } );
		}

		TempData[ "Message" ] = $"Saved {linked.Title}.";

		return RedirectToPage( "/Admin/Events/Index", new { site = AdminSite.Club } );
	}

	public async Task<IActionResult> OnPostDeleteOccurrenceAsync( int occurrenceId )
	{
		if ( await LoadAsync() is not { } linked || linked.Occurrences.SingleOrDefault( o => o.Id == occurrenceId ) is not { } occurrence ) return NotFound();
		var name = OccurrenceName( linked, occurrence );

		var gallery = await db.MediaFiles.Where( m => m.EventOccurrenceId == occurrenceId ).ToListAsync();

		if ( gallery.Count > 0 && drafts.AnyOpen() )
		{
			TempData[ "Error" ] = BrochureDrafts.DeleteOff( name, "occurrence" );
			return RedirectToPage( new { site = AdminSite.Club, id = linked.Id } );
		}

		var removed = await EventPromotions.RemoveAsync( db, EventPromotions.Listed( db ).Where( u => u.EventOccurrenceId == occurrenceId ) );
		db.EventOccurrences.Remove( occurrence );
		await db.SaveChangesAsync();

		foreach ( var image in gallery )
		{
			uploads.DeleteFiles( image );
		}

		TempData[ "Message" ] = $"Deleted {name}{EventPromotions.Removed( removed )}.";

		return RedirectToPage( new { site = AdminSite.Club, id = linked.Id } );
	}

	/// <returns>The confirm text for deleting the occurrence <paramref name="row"/> of <paramref name="title"/>.</returns>
	public static string DeleteOccurrenceConfirm( string title, OccurrenceRow row ) =>
		$"{( row.When == "" ? $"This {title} occurrence" : $"{title} · {row.When}" )} will be deleted, with its gallery images.{EventPromotions.Warning( row.Promotions )}";

	/// <returns>"Adult Doubles Tournament · Aug 7-9, 2026", an occurrence's name.</returns>
	public static string OccurrenceName( Event linked, EventOccurrence occurrence ) =>
		EventDates.Text( occurrence.FirstDate, occurrence.LastDate ) is { Length: > 0 } dates ? $"{linked.Title} · {dates}" : linked.Title;

	private void AddError( string property, string message ) =>
		ModelState.AddModelError( $"{nameof( Input )}.{property}", message );

	[GeneratedRegex( @"^[a-z0-9]+(-[a-z0-9]+)*$" )]
	private static partial Regex SlugPattern();

	/// <returns>The tracked event in the route with its occurrences, the site options and occurrence rows loaded; null when adding or not found.</returns>
	private async Task<Event?> LoadAsync()
	{
		Sites = await db.Sites.AsNoTracking().OrderBy( s => s.Id ).Select( s => new OccurrenceForm.Option( s.Id, s.Name ) ).ToListAsync();
		Current = Id is null ? null : await db.Events.Include( e => e.Occurrences ).SingleOrDefaultAsync( e => e.Id == Id && !e.IsDeleted );

		if ( Current is not null )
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
