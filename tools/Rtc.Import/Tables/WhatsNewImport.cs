using Rtc.Import.Report;

namespace Rtc.Import.Tables;

/// <summary>What's New items Terry entered on the site, kept so a re-import doesn't lose them; their images come from <c>Import:WhatsNewPhotosPath</c>.</summary>
public static class WhatsNewImport
{
	private sealed record Image( string File, string FolderCode, string? Caption );

	private sealed record Banner( string Text, string LinkText, string LinkUrl );

	/// <param name="Promotes">The event and date an event promotion is for; its title and text come from the event.</param>
	private sealed record Added(
		string Title,
		DateOnly ShowFrom,
		DateOnly? ShowUntil,
		Image[] Images,
		UpdateImageStyle ShownAs = UpdateImageStyle.Thumbnail,
		int ImageFocus = 50,
		int? FlyerShowPercent = null,
		string? Body = null,
		Banner? Banner = null,
		( string Title, DateOnly FirstDate )? Promotes = null );

	private static readonly Added[] fromTerry =
	[
		new(
			"Ladies Night Out",
			new DateOnly( 2026, 11, 27 ),
			new DateOnly( 2027, 3, 20 ),
			[ new( "LadiesNightOut-2026.jpg", MediaFolder.FlyersCode, "Ladies Night Out!!!" ) ],
			UpdateImageStyle.FlyerLink,
			FlyerShowPercent: 70,
			Promotes: ( "Ladies Night Out", new DateOnly( 2027, 3, 20 ) ) ),
		new(
			"Fall Shout Out!",
			new DateOnly( 2026, 11, 27 ),
			new DateOnly( 2026, 12, 27 ),
			[ new( "FallShoutOut-01.jpg", MediaFolder.ShoutOutsCode, "Daniel McKie" ), new( "FallShoutOut-02.jpg", MediaFolder.ShoutOutsCode, "Theo Li" ) ],
			ImageFocus: 25,
			Body: """
			**Impressive two months of the competition for our players!**

			Level 5 Open: Baseline Fall Cup (Boys 14s/18s); Minneapolis, MN; September 11-13, 2026.
			1. Daniel McKie - 1st place; Boys’ 18 & under singles

			Level 3 Open: Rochester, MN; September 12-14, 2026.
			1. Mia Huang - runner up, south draw, Girls’ 12 & under singles
			[Show More...](show-more)
			Level 5 Open: Baseline Fall Cup (Boys 12s/16s); Minneapolis, MN; September 18-20, 2026.
			1. Otto Miller - 1st place; Boys’ 12 & under singles
			2. Otto Miller/Landon Crossley - 3rd place, Boys’ 12 & under doubles
			3. Gabriel David/ Rogers Yang - 2nd place, Boys’ 16 & under doubles

			Level 6: Eden Prairie LifeTime Fall Boys 12s-18s and Girls 12s and 14s Tune-Up; September 18-20, 2026.
			1. Theo Li - 3rd place, Boys’ 12 & under singles

			Level 6: St. Louis Park - Life Time; September 25-27.
			1. Hunter Lanza - 2nd place, Boys’ 18 & under singles

			USTA Junior Circuit: Rochester Athletic Club; Rochester, MN; September 27, 2026.
			1. Gwenyth Buzzel - 2nd place, Girls’ 10 & under singles - green, group 1
			2. Liya Chiu - 2nd place, Girls’ 10 $ under singles - green, group 2

			Level 5 Open: Western Wisconsin L5 (Boys)
			1. Daniel McKie - 2nd place, Boys’ 16 & under singles
			2. Daniel McKie/Michael Teng - 2nd place, Boys’ 16 & under doubles

			Level 7: Rochester Athletic Club (B 12-18), Rochester, MN; October 11, 2026.
			1. Theo Li - 1st place, Boys’ 14 & under singles
			2. Otto Miller  - 1st place, Boys’ 16 & under singles
			3. Noah Gonzalez - 1st place, Boys’ 18 & under singles

			Level 4 Closed: Boys Dominant Duo, Baseline Tennis Center, Minneapolis, MN, October 16-18.
			1. Yenkai Chiu/Demirci Kaan: 1st place consolation draw, Boys’ 12 & under
			2. Noah Gonzalez/ Gavin Derosier: 3rd place, Boys’ 12 & under

			**Congrats!** 💪🏼 🎾
			""",
			Banner: new(
				"Impressive two months of the competition for our players!",
				"Facebook Post",
				"https://www.facebook.com/RochesterTennisConnectionRTC/posts/pfbid09K4JnFPrAqJeq7asaa8Tcv7SqksbWLP95YM7RGGe8GUxyE59AQiKnTgHavYaYGRwl?rdid=KmSOJkt3dvxtBTpz#" ) )
	];

	/// <summary>What's New's order as Terry dragged it; an update not named keeps the import's order after these.</summary>
	private static readonly string[] order =
	[
		"Ladies Night Out",
		"Fall Shout Out!",
		"Court Reservations",
		"Free Adult Beginner/Advanced Beginner Lessons",
		"Rochester City Championships",
		"Adult Doubles Tournament",
		"Members Daytime Play Package"
	];

	/// <summary>Adds Terry's items after <see cref="UpdateImport"/> has added the source's, then puts every update in Terry's order.</summary>
	public static void Import( string photosPath, string dataPath, RtcDbContext db, ImportReport report )
	{
		var media = report.Table( "MediaFile (What's New photos)", sourceRows: fromTerry.Sum( a => a.Images.Length ), "Folder", "FileName", "Caption", "FilePath", "ThumbPath", "Stored size", "UploadedAt" );
		var table = report.Table( "Update (entered on the site)", sourceRows: fromTerry.Length, "Title", "ShowFrom", "ShowUntil", "Event", "Shown As" );
		var folders = db.MediaFolders.Local.ToDictionary( f => f.Code );
		var sort = db.Updates.Local.Count;

		foreach ( var added in fromTerry )
		{
			var where = $"Update \"{added.Title}\"";
			EventOccurrence? linked = null;

			if ( added.Promotes is { } promotes )
			{
				linked = db.EventOccurrences.Local.SingleOrDefault( o => o.Event.Title == promotes.Title && o.FirstDate == promotes.FirstDate );
				if ( linked is null )
				{
					table.NotParsed( where, $"{promotes.Title} {promotes.FirstDate:yyyy-MM-dd}", "Its event date wasn't imported; not imported" );
					continue;
				}
			}

			var row = new Update
			{
				Title = linked?.Event.Title ?? added.Title,
				Body = added.Body?.ReplaceLineEndings( "\n" ),
				EventOccurrence = linked,
				ShowFrom = added.ShowFrom,
				ShowUntil = added.ShowUntil,
				ShowAsBanner = added.Banner is not null,
				BannerText = added.Banner?.Text,
				BannerLinkText = added.Banner?.LinkText,
				BannerLinkUrl = added.Banner?.LinkUrl,
				ImageShownAs = added.ShownAs,
				ImageFocus = added.ImageFocus,
				FlyerShowPercent = added.FlyerShowPercent,
				Sort = ++sort
			};

			var photoSort = 0;
			foreach ( var image in added.Images )
			{
				var file = MediaImport.AddFile( image.File, folders[ image.FolderCode ], image.Caption, photosPath, dataPath, db, media );
				row.Photos.Add( new Photo { MediaFile = file, List = PhotoList.Update, Sort = ++photoSort, Active = true } );
			}

			db.Updates.Add( row );
			table.Moved( where, "(entered on the site)", "Kept from Terry's database so a re-import doesn't lose it (Terry, 2026-11-27)" );
			table.Row( row.Title, $"{row.ShowFrom:yyyy-MM-dd}", $"{row.ShowUntil:yyyy-MM-dd}", linked?.Event.Title, row.ImageShownAs );
		}

		var ordered = db.Updates.Local
			.OrderBy( u => Array.IndexOf( order, u.Title ) is var i and >= 0 ? i : order.Length )
			.ThenBy( u => u.Sort )
			.ToList();

		for ( var i = 0; i < ordered.Count; i++ )
		{
			ordered[ i ].Sort = i + 1;
		}

		table.Moved( "Update order", "(dragged on the site)", string.Join( ", ", ordered.Select( u => u.Title ) ) );
	}
}