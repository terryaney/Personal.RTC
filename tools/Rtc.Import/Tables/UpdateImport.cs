using System.Globalization;
using Rtc.Import.Report;
using Rtc.Import.Source;

namespace Rtc.Import.Tables;

public static class UpdateImport
{
	/// <param name="EventTitle">Set for an update that is a card for an event; its text comes from the event.</param>
	/// <param name="Differences">Source line prefix → how Terry resolved its difference from the linked event; listed under Moved.</param>
	/// <param name="Banner">Set for the update in the home page's announce strip, as the approved prototype shows it.</param>
	/// <param name="ImageFile">The old img file of the library photo shown on the update's card; a mock until staff pick one.</param>
	private sealed record Approved(
		string Title,
		string? Body = null,
		string? EventTitle = null,
		DateOnly? ShowUntil = null,
		string? ShowUntilReason = null,
		Dictionary<string, string>? Differences = null,
		Banner? Banner = null,
		string? ImageFile = null );

	private sealed record Banner( string Text, string LinkText, string LinkUrl );

	private static readonly Dictionary<string, Approved> approved = new()
	{
		[ "Rochester City Championships" ] = new(
			"Rochester City Championships",
			EventTitle: "Rochester City Championships",
			Differences: new()
			{
				[ "Date:" ] = "the event's June 19–21, 2026 shows (it starts with Friday night's round robin)",
				[ "Parent Child Doubles" ] = "the divisions are now in the event's approved text"
			} ),
		[ "Adult Doubles Tournament" ] = new(
			"Adult Doubles Tournament",
			EventTitle: "Adult Doubles Tournament",
			Differences: new()
			{
				[ "Cost:" ] = "\"max of 2 events\" is now in the event's approved text"
			} ),
		[ "Court Reservations" ] = new(
			"Court Reservations",
			"""
			Public players and Mayo Fellows Association members can reserve courts 7 days in advance and pay the court fee when they book. Guest fees are paid at the desk at check-in, where you'll get your court.

			Cancel more than 24 hours ahead for a refund. Members' accounts are charged for courts not cancelled more than 24 hours ahead.
			""" ),
		[ "Members Daytime Play Package" ] = new(
			"Members Daytime Play Package",
			"""
			For $99 a month, members can play 1.5 hours of singles or 2 hours of doubles, Monday to Friday, 8am–4pm.

			- Play up to 5 days a week with no court fees
			- Month to month, no long-term commitment
			""",
			ShowUntil: new DateOnly( 2026, 11, 15 ),
			ShowUntilReason: "the package isn't offered now (Terry, 2026-11-16); staff reschedule it if it returns" ),
		[ "Free Adult Beginner/Advanced Beginner Lessons" ] = new(
			"Free Adult Beginner/Advanced Beginner Lessons",
			"""
			Free lessons for adults (18+) who are new to tennis or building on the basics, on the first Saturday of each month, 3:30–4:30pm. Open to members and the public, with drills and play-based instruction.

			Sign up at the front desk or call 507-288-4851.
			""",
			Banner: new( "1st Saturday of each month, 3:30–4:30pm. Members and public welcome.", "Sign up: (507) 288-4851", "tel:+15072884851" ),
			ImageFile: "Gallery.HomeImage1.jpg" )
	};

	private static readonly Dictionary<string, string> notImported = new()
	{
		[ "Ice Create Tourney" ] = "image-only 2024 update, long expired",
		[ "Racket Stringing" ] = "repeats the Pro Shop stringing prices",
		[ "June Pro Shop Sale" ] = "2024 sale, long expired",
		[ "Raise the Net at Kutzky Park" ] = "Raise the Net is retired (Terry, 2026-11-16)"
	};

	public static void Import( RtcSettings source, IReadOnlyDictionary<string, EventOccurrence> events, IReadOnlyDictionary<string, MediaFile> media, RtcDbContext db, ImportReport report )
	{
		var table = report.Table( "Update", sourceRows: source.Updates.Length, "Sort", "Title", "ShowFrom", "ShowUntil", "Event", "Body" );

		foreach ( var missing in approved.Keys.Where( k => !source.Updates.Any( u => u.Title == k ) ) )
		{
			table.NotParsed( "Updates", missing, "Has approved copy but no source update" );
		}

		var sort = 0;
		foreach ( var item in source.Updates )
		{
			var where = $"Update \"{item.Title}\"";
			var lines = item.Content.SelectMany( c => c.Values.Select( v => $"{c.Key}: {v}" ) ).ToArray();

			if ( notImported.TryGetValue( item.Title, out var reason ) )
			{
				table.Moved( where, string.Join( "\n", lines ), $"Not imported: {reason}" );
				continue;
			}

			if ( !approved.TryGetValue( item.Title, out var copy ) )
			{
				table.NotParsed( where, item.Title, "No approved copy; not imported" );
				continue;
			}

			EventOccurrence? linked = null;
			if ( copy.EventTitle is not null && !events.TryGetValue( copy.EventTitle, out linked ) )
			{
				table.NotParsed( where, copy.EventTitle, "Its event wasn't imported; update not imported" );
				continue;
			}

			var row = new Update
			{
				Title = linked?.Event.Title ?? copy.Title,
				Body = copy.Body,
				EventOccurrence = linked,
				ShowFrom = item.Start is { } start ? DateOnly.FromDateTime( start ) : null,
				ShowUntil = copy.ShowUntil ?? ( item.End is { } end ? DateOnly.FromDateTime( end ) : linked?.LastDate ?? linked?.FirstDate ),
				ShowAsBanner = copy.Banner is not null,
				BannerText = copy.Banner?.Text,
				BannerLinkText = copy.Banner?.LinkText,
				BannerLinkUrl = copy.Banner?.LinkUrl,
				Sort = ++sort
			};

			if ( copy.Banner is not null )
			{
				table.Moved( where, "(prototype-3-court-lines.html announce strip)", $"Banner: {copy.Banner.Text} · {copy.Banner.LinkText} → {copy.Banner.LinkUrl}" );
			}

			var image = copy.ImageFile is { } file ? media.GetValueOrDefault( file ) : null;
			if ( image is not null )
			{
				row.Photos.Add( new Photo { MediaFile = image, List = PhotoList.Update, Sort = 1, Active = true } );
				table.Moved( where, "(no image on the old site)", $"Image: {image.FilePath}, a mock to show the card picture until staff pick one (Terry, 2026-11-20)" );
			}
			else if ( copy.ImageFile is not null )
			{
				table.NotParsed( where, copy.ImageFile, "Mock image not imported; the update has no image" );
			}

			if ( copy.ShowUntil is not null )
			{
				table.Moved( $"{where} End", item.End?.ToString( "yyyy-MM-dd", CultureInfo.InvariantCulture ) ?? "(none)", $"ShowUntil = {Format( copy.ShowUntil )}: {copy.ShowUntilReason}" );
			}

			foreach ( var line in item.Content.SelectMany( c => c.Values ) )
			{
				var difference = copy.Differences?.FirstOrDefault( d => line.StartsWith( d.Key, StringComparison.OrdinalIgnoreCase ) );
				if ( difference is { Key: not null } found )
				{
					table.Moved( where, line, $"Not imported: {found.Value}" );
				}
				else
				{
					table.Moved( where, line, linked is null ? "Replaced by approved copy (RTC-07, 2026-11-16)" : $"Not imported: shown from the linked event \"{linked.Event.Title}\"" );
				}
			}

			db.Updates.Add( row );
			table.Row( row.Sort, row.Title, Format( row.ShowFrom ), Format( row.ShowUntil ), linked?.Event.Title, row.Body );
		}
	}

	private static string Format( DateOnly? date ) => date?.ToString( "yyyy-MM-dd", CultureInfo.InvariantCulture ) ?? "";
}
