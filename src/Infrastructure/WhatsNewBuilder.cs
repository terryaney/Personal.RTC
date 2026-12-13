using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Infrastructure;

/// <summary>The home page's What's New section: the live updates in sort order, led by the featured one. <c>_WhatsNew</c> renders it.</summary>
public static class WhatsNewBuilder
{
	/// <param name="Html">The update's rendered text; empty when it has none.</param>
	/// <param name="Figure">Set only on the lead card.</param>
	/// <param name="Event">Set for an update that promotes an event.</param>
	/// <param name="Images">The update's images in order, the card showing the first; null when it has none.</param>
	/// <param name="IsFlyer">Set only with <paramref name="Images"/>: the card is the first image whole and the text, with no label, title, figure or event details.</param>
	/// <param name="LinkUrl">Set only on a Flyer: its image opens this page (path base included) in place of the photo viewer.</param>
	/// <param name="FlyerShowPercent">How much of a Flyer shows before it fades; null lines it up with its row (<c>Scripts/shared/flyers.ts</c>).</param>
	public sealed record Card( string Title, string? Label, string Html, string? Figure, string? FigureNote, EventDetails? Event, PhotoViewer.Gallery? Images = null, bool IsFlyer = false, string? LinkUrl = null, int? FlyerShowPercent = null );

	/// <param name="Month">The date block's month, e.g. "June" or "Jun-Jul".</param>
	/// <param name="Days">The date block's days, e.g. "19-21".</param>
	/// <param name="Times">The date block's last line, e.g. "7:00-9:00pm"; null with no set time.</param>
	/// <param name="Html">The event's rendered text.</param>
	public sealed record EventDetails( string Month, string Days, string? Times, string? Who, string? Where, string? Cost, DateOnly? EntryDeadline, string? EntryFormUrl, string Html, EventTheme Theme = EventTheme.None );

	/// <summary>One update's line in the home page banner strip, under the hero photo.</summary>
	/// <param name="LinkUrl">The link's href, path base included; null with no link.</param>
	public sealed record BannerLine( string Title, string? Text, string? LinkText, string? LinkUrl, bool LinkOpensNewTab );

	/// <param name="Banners">The live updates shown in the banner strip, in sort order; the strip shows even when empty.</param>
	public sealed record Section( Card? Lead, IReadOnlyList<Card> Others, IReadOnlyList<BannerLine> Banners )
	{
		public bool IsEmpty => Lead is null && Others.Count == 0;

		/// <summary>The cards' images for the page's photo viewer.</summary>
		public PhotoViewer Viewer => new( [ .. new[] { Lead }.Concat( Others ).Where( c => c?.LinkUrl is null ).Select( c => c?.Images ).OfType<PhotoViewer.Gallery>() ] );
	}

	/// <returns>The last day an update shows: an event's promotion leaves What's New two days before the event, when This Week at RTC takes it over, but stays in the banner through the event.</returns>
	public static DateOnly? ShownUntil( Update update ) =>
		update.EventOccurrence is { } occurrence
			? update.ShowAsBanner ? EventEnd( occurrence ) : occurrence.FirstDate?.AddDays( -2 )
			: update.ShowUntil;

	public static DateOnly? EventEnd( EventOccurrence occurrence ) => occurrence.LastDate ?? occurrence.FirstDate;

	private static bool LeftForThisWeek( Update update, DateOnly tomorrow ) => update.EventOccurrence?.FirstDate is { } first && first <= tomorrow;

	public static bool IsLive( DateOnly? from, DateOnly? until, DateOnly today ) =>
		( from is null || from <= today ) && ( until is null || until >= today );

	/// <param name="editing">The update being edited, as its form reads, with its <see cref="Update.EventOccurrence"/> and event loaded: it shows in its sort position even when it isn't live today, after any update with the same sort.</param>
	/// <param name="preview">Marks staff text problems, as the editor's preview does.</param>
	/// <param name="editingImages">The image ids <paramref name="editing"/>'s form holds, in order, in place of its saved images.</param>
	/// <param name="editingFocus">The Crop the form holds for the first of <paramref name="editingImages"/>, in place of its saved one.</param>
	public static async Task<Section> BuildAsync( RtcDbContext db, DateOnly today, IReadOnlyDictionary<string, string?> values, bool preview, string pathBase, Update? editing = null, IReadOnlyList<int>? editingImages = null, int? editingFocus = null )
	{
		var tomorrow = today.AddDays( 1 );
		var updates = await db.Updates.AsNoTracking()
			.Include( u => u.EventOccurrence ).ThenInclude( o => o!.Event ).ThenInclude( e => e.Site )
			.Include( u => u.EventOccurrence ).ThenInclude( o => o!.EntryFormDocument )
			.Where( u => ( u.ShowFrom == null || u.ShowFrom <= today ) && ( u.EventOccurrenceId != null || u.ShowUntil == null || u.ShowUntil >= today ) )
			.ToListAsync();
		updates.RemoveAll( u => u.EventOccurrence is { } occurrence && EventEnd( occurrence ) < today );

		if ( editing is not null )
		{
			updates.RemoveAll( u => u.Id == editing.Id );
			updates.Add( editing );
		}

		var updateIds = updates.Select( u => u.Id ).ToList();
		var saved = await db.Photos.AsNoTracking()
			.Where( p => p.Active && p.UpdateId != null && updateIds.Contains( p.UpdateId.Value ) )
			.OrderBy( p => p.Sort ).ThenBy( p => p.Id )
			.Select( p => new { UpdateId = p.UpdateId!.Value, p.MediaFileId } )
			.ToListAsync();
		var imageIdsOf = saved.GroupBy( p => p.UpdateId ).ToDictionary( g => g.Key, g => g.Select( p => p.MediaFileId ).ToList() );
		if ( editing is not null && editingImages is not null )
		{
			imageIdsOf[ editing.Id ] = [ .. editingImages ];
		}

		var mediaIds = imageIdsOf.Values.SelectMany( ids => ids ).Distinct().ToList();
		var media = await db.MediaFiles.AsNoTracking().Where( m => mediaIds.Contains( m.Id ) ).ToDictionaryAsync( m => m.Id );

		PhotoViewer.Gallery? Gallery( Update update, string title )
		{
			var photos = imageIdsOf.GetValueOrDefault( update.Id, [] )
				.Select( id => media.GetValueOrDefault( id ) )
				.OfType<MediaFile>()
				.Select( ( m, i ) => new PhotoViewer.Photo( $"~/{m.FilePath}", $"~/{m.ThumbPath ?? m.FilePath}", m.Caption,
					i == 0 && update == editing && editingImages is not null ? editingFocus : m.Focus ) )
				.ToList();

			return photos.Count == 0 ? null : new( $"update-{update.Id}", title, photos );
		}

		var all = updates.OrderBy( u => u.Sort ).ThenBy( u => u == editing ).ThenBy( u => u.Id ).ToList();
		var ordered = all.Where( u => u == editing || !LeftForThisWeek( u, tomorrow ) ).ToList();
		var lead = editing is { IsFeatured: true } ? editing : ordered.FirstOrDefault( u => u.IsFeatured && u != editing );

		var eventPages = new Dictionary<Update, string>();
		foreach ( var update in updates.Where( u => u.EventOccurrence is not null && ( string.IsNullOrWhiteSpace( u.Body ) || u.ImageShownAs == UpdateImageStyle.FlyerLink ) ) )
		{
			if ( await Pages.Admin.PublicPage.EventAsync( db, update.EventOccurrence!.EventId, update.EventOccurrence.Id ) is { } page )
			{
				eventPages[ update ] = $"{pathBase}{page[ 1.. ]}";
			}
		}

		Card ToCard( Update update, bool isLead )
		{
			var title = update.EventOccurrence?.Event.Title ?? update.Title;
			var images = Gallery( update, title );
			var eventPage = eventPages.GetValueOrDefault( update );
			var linkUrl = update.ImageShownAs == UpdateImageStyle.FlyerLink && images is not null ? eventPage : null;

			return new(
				title,
				update.Label,
				eventPage is not null && linkUrl is null && string.IsNullOrWhiteSpace( update.Body )
					? $"<p>View <a href=\"{System.Net.WebUtility.HtmlEncode( eventPage )}\">event details</a>.</p>"
					: UpdateText.Render( update.Body, values, preview, pathBase ).Html,
				isLead ? update.FeatureFigure : null,
				isLead ? update.FeatureFigureNote : null,
				update.EventOccurrence is { } linked ? Details( linked, values, preview, pathBase ) : null,
				images,
				update.ImageShownAs != UpdateImageStyle.Thumbnail && images is not null,
				linkUrl,
				update.FlyerShowPercent
			);
		}

		BannerLine ToBanner( Update update )
		{
			var link = update.BannerLinkUrl is { } url ? StaffText.Link( url, pathBase ) : default;
			return new( update.EventOccurrence?.Event.Title ?? update.Title, update.BannerText, update.BannerLinkText, link.Href, link.NewTab );
		}

		return new(
			lead is null ? null : ToCard( lead, true ),
			[ .. ordered.Where( u => u != lead ).Select( u => ToCard( u, false ) ) ],
			[ .. all.Where( u => u.ShowAsBanner ).Select( ToBanner ) ]
		);
	}

	private static EventDetails Details( EventOccurrence linked, IReadOnlyDictionary<string, string?> values, bool preview, string pathBase )
	{
		var first = linked.FirstDate;
		var last = linked.LastDate ?? first;
		var ( month, days ) = first is not { } start || last is not { } end ? ( "", "" )
			: start == end ? ( $"{start:MMMM}", $"{start.Day}" )
			: start.Month == end.Month && start.Year == end.Year ? ( $"{start:MMMM}", $"{start.Day}-{end.Day}" )
			: ( $"{start:MMM}-{end:MMM}", $"{start.Day}-{end.Day}" );

		return new(
			month,
			days,
			Pages.Admin.Events.EventDates.Times( linked.StartTime, linked.EndTime ),
			linked.Event.Who,
			linked.Event.Site?.Name ?? linked.Event.LocationText,
			linked.CostText,
			linked.EntryDeadline,
			linked.EntryFormDocument is { } form ? $"{pathBase}{DocumentUploads.PublicPath( form.FileName )}" : null,
			StaffText.Render( linked.Body, values, preview, pathBase ).Html,
			linked.Event.Theme
		);
	}
}
