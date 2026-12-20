using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Shared;
using Photo = Rtc.Web.Pages.Shared.PhotoViewer.Photo;

namespace Rtc.Web.Pages.Events;

/// <summary>The events the public site shows: every dated occurrence of an event not deleted, with its photos, loaded once per page.</summary>
public static partial class EventList
{
	public enum Status { Upcoming, Now, Past }

	/// <summary>One dated occurrence.</summary>
	/// <param name="Photos">The gallery in order; the Thumbnail is only in it when staff put it there too.</param>
	/// <param name="Lead">The Thumbnail, else the gallery's first, else the first photo of the event's latest earlier date that has one; null draws the court.</param>
	/// <param name="IsLatest">The event's last date, which <c>/events/{slug}</c> shows; every other date has its year's page.</param>
	/// <param name="SummaryHtml">The rendered Closing Summary once the last day has passed; empty otherwise.</param>
	/// <param name="Summary"><paramref name="SummaryHtml"/> as plain text, for the lines a tile or Previous Years box shows.</param>
	/// <param name="TextHtml">The occurrence's rendered text while still to come, for its tile; empty once past.</param>
	public sealed record Dated(
		Event Event, EventOccurrence Occurrence, DateOnly First, DateOnly Last, Status Status,
		IReadOnlyList<Photo> Photos, Photo? Lead, bool IsLatest, string SummaryHtml, string Summary, string TextHtml )
	{
		public int Year => First.Year;

		public string Title => Occurrence.Title ?? Event.Title;

		public string? Who => Occurrence.Who ?? Event.Who;

		public bool IsPast => Status == Status.Past;

		public bool IsIndoor => Event.Site?.Code == "indoor";

		public string Path => IsLatest ? $"~/events/{Event.Slug}" : $"~/events/{Event.Slug}/{Year}";

		/// <summary>The viewer's key for this date's photos.</summary>
		public string GalleryKey => $"event-{Occurrence.Id}";

		public PhotoViewer.Gallery Gallery => new( GalleryKey, $"{Title}, {Year}", Photos );
	}

	/// <param name="edited">An unsaved version of one of an event's dates (Id 0 when adding), with its Image and EntryFormDocument; it replaces the saved one, for the admin's live preview.</param>
	/// <returns>Dates by first day, then title.</returns>
	public static async Task<IReadOnlyList<Dated>> LoadAsync( RtcDbContext db, SiteValuesCache.Snapshot values, string pathBase, DateOnly today, EventOccurrence? edited = null, bool showEditedGallery = true )
	{
		var eventId = edited?.EventId;
		var events = await db.Events.AsNoTracking()
			.Include( e => e.Site )
			.Include( e => e.Occurrences.Where( o => o.FirstDate != null ) ).ThenInclude( o => o.Image )
			.Include( e => e.Occurrences.Where( o => o.FirstDate != null ) ).ThenInclude( o => o.EntryFormDocument )
			.Where( e => !e.IsDeleted && ( eventId == null || e.Id == eventId ) )
			.ToListAsync();
		var ids = events.SelectMany( e => e.Occurrences ).Select( o => o.Id ).ToList();
		var galleries = ( await db.MediaFiles.AsNoTracking()
			.Where( m => m.EventOccurrenceId != null && ids.Contains( m.EventOccurrenceId.Value ) )
			.OrderBy( m => m.Sort ).ThenBy( m => m.Id )
			.ToListAsync() )
			.ToLookup( m => m.EventOccurrenceId!.Value );

		if ( edited is not null && events.SingleOrDefault( e => e.Id == edited.EventId ) is { } owner )
		{
			owner.Occurrences.RemoveAll( o => o.Id == edited.Id );
			edited.Event = owner;

			if ( edited.FirstDate is not null )
			{
				owner.Occurrences.Add( edited );
			}
		}

		var dates = new List<Dated>();

		foreach ( var linked in events )
		{
			var texts = values.Texts( linked.Site?.Code );
			var ordered = linked.Occurrences.OrderBy( o => o.FirstDate ).ThenBy( o => o.Id ).ToList();
			Photo? previous = null;

			for ( var i = 0; i < ordered.Count; i++ )
			{
				var occurrence = ordered[ i ];
				var gallery = !showEditedGallery && occurrence == edited ? [] : galleries[ occurrence.Id ].ToList();
				var thumbnail = occurrence.Image is { } image ? image : null;
				var photos = new List<Photo>( gallery.Select( ToPhoto ) );
				var lead = thumbnail is not null ? ToPhoto( thumbnail ) : photos.FirstOrDefault() ?? previous;

				dates.Add( For( linked, occurrence, photos, lead, i == ordered.Count - 1, texts, pathBase, today ) );
				previous = ( thumbnail is not null && gallery.All( m => m.Id != thumbnail.Id ) ? lead : photos.FirstOrDefault() ) ?? previous;
			}
		}

		return [ .. dates.OrderBy( d => d.First ).ThenBy( d => d.Event.Title ) ];
	}

	/// <summary>A date from its rows and photos (the component sheet's made-up ones too); <paramref name="occurrence"/> has a first day.</summary>
	public static Dated For(
		Event linked, EventOccurrence occurrence, IReadOnlyList<Photo> photos, Photo? lead, bool isLatest,
		IReadOnlyDictionary<string, string?> texts, string pathBase, DateOnly today )
	{
		var first = occurrence.FirstDate!.Value;
		var last = occurrence.LastDate is { } end && end >= first ? end : first;
		var status = last < today ? Status.Past : first <= today ? Status.Now : Status.Upcoming;
		var summaryHtml = status == Status.Past ? StaffText.Render( occurrence.ClosingSummary, texts, false, pathBase ).Html : "";

		var textHtml = status == Status.Past ? "" : StaffText.Render( occurrence.Body, texts, false, pathBase ).Html;

		return new Dated( linked, occurrence, first, last, status, photos, lead, isLatest, summaryHtml, PlainText( summaryHtml ), textHtml );
	}

	/// <returns>Still to come or on now, soonest first.</returns>
	public static IReadOnlyList<Dated> ComingUp( IReadOnlyList<Dated> dates ) => [ .. dates.Where( d => !d.IsPast ) ];

	/// <returns>Past dates whose first day is in <paramref name="year"/>, latest first.</returns>
	public static IReadOnlyList<Dated> PastIn( IReadOnlyList<Dated> dates, int year ) =>
		[ .. dates.Where( d => d.IsPast && d.Year == year ).OrderByDescending( d => d.First ).ThenBy( d => d.Event.Title ) ];

	private static Photo ToPhoto( MediaFile file ) => new( "~/" + file.FilePath, "~/" + ( file.ThumbPath ?? file.FilePath ), file.Caption, file.Focus );

	/// <returns>The rendered text's words without its markup, for a tile's three lines.</returns>
	private static string PlainText( string html ) =>
		WhiteSpace().Replace( WebUtility.HtmlDecode( Tags().Replace( html, " " ) ), " " ).Trim();

	[GeneratedRegex( "<[^>]+>" )]
	private static partial Regex Tags();

	[GeneratedRegex( @"\s+" )]
	private static partial Regex WhiteSpace();
}
