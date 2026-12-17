using Rtc.Import.Report;

namespace Rtc.Import.Tables;

/// <summary>What's New items Terry entered on the site, kept so a re-import doesn't lose them; their images come from <c>Import:WhatsNewPhotosPath</c>, event flyers from <c>Import:FlyersPath</c>.</summary>
public static class WhatsNewImport
{
	/// <param name="EventFlyer">The file is in <c>Import:FlyersPath</c>, not the What's New photos.</param>
	/// <param name="Focus">The photo's Crop, in percent from the top; null for Default.</param>
	private sealed record Image( string File, string FolderCode, string? Caption, bool EventFlyer = false, int? Focus = null );

	private sealed record Banner( string Text, string LinkText, string LinkUrl );

	/// <param name="Promotes">The event and date an event promotion is for; its title and text come from the event.</param>
	private sealed record Added(
		string Title,
		DateOnly ShowFrom,
		DateOnly? ShowUntil,
		Image[] Images,
		UpdateImageStyle ShownAs = UpdateImageStyle.Thumbnail,
		int? FlyerShowPercent = null,
		string? Body = null,
		Banner? Banner = null,
		( string Title, DateOnly FirstDate )? Promotes = null,
		bool Featured = false );

	private static readonly Added[] fromTerry =
	[
		new(
			"Fall Shout Out!",
			new DateOnly( 2026, 12, 1 ),
			new DateOnly( 2026, 12, 25 ),
			[
				new( "FallShoutOut-01.jpg", MediaFolder.ShoutOutsCode, "Daniel McKie", Focus: 25 ),
				new( "FallShoutOut-02.jpg", MediaFolder.ShoutOutsCode, "Theo Li" )
			],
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
			2. Liya Chiu - 2nd place, Girls’ 10 & under singles - green, group 2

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
				"https://www.facebook.com/RochesterTennisConnectionRTC/posts/pfbid09K4JnFPrAqJeq7asaa8Tcv7SqksbWLP95YM7RGGe8GUxyE59AQiKnTgHavYaYGRwl?rdid=KmSOJkt3dvxtBTpz#" ) ),
		new(
			"Legend Alert!",
			new DateOnly( 2026, 11, 30 ),
			new DateOnly( 2026, 12, 30 ),
			[ new( "LegendAlert.jpg", MediaFolder.ShoutOutsCode, "Erich Grabowski - Legend" ) ],
			Body: """
			Please join us in celebrating RTC’s resident Southern gentleman. The *Mustachioed Mississippi Marvel*, (otherwise known as Erich Grabowski), has been a prominent fixture of the club over the years; gracing Rochester’s tennis courts and community with his finesse, knowledge and charming drawl.

			It should come as no surprise that he has made his mark elsewhere, and long before he ventures into the frozen North.

			[Show More](show-more)

			On April 19, 2026, Erich was honored during a dedication ceremony at Gulfport High School in Mississippi. He coached tennis and taught AP classes for 3 decades; **leading his athletes to an impressive win-loss record of 213-42!**

			The school’s court complex is now named after Coach Erich - and it is an honor well-deserved and more than earned.

			We are so blessed to have Erich as a member of our community, and hope that he feels as appreciated here as he clearly is in Gulfport. If you cross paths with this dapper, wry gentleman, please give him your regards and a hearty congratulations!
			""" ),
		new(
			"APD Drop Ins",
			new DateOnly( 2026, 11, 30 ),
			null,
			[ new( "adp-dropin.jpg", MediaFolder.FlyersCode, "APD Drop Ins" ) ],
			UpdateImageStyle.Flyer ),
		new(
			"State Champs!!!!",
			new DateOnly( 2026, 12, 1 ),
			new DateOnly( 2026, 12, 31 ),
			[
				new( "StateChamps-01.jpg", MediaFolder.ShoutOutsCode, "Mayo Girls" ),
				new( "StateChamps-02.jpg", MediaFolder.ShoutOutsCode, "Malea Diehn" ),
				new( "StateChamps-03.jpg", MediaFolder.ShoutOutsCode, "Lake City Girls" ),
				new( "StateChamps-04.jpg", MediaFolder.ShoutOutsCode, "Thérèse Bauer and Rylee Thieren" )
			],
			Body: """
			**Congratulations to Rochester Mayo and Lake City Girls’ Tennis Teams on a great season!** 🎾

			The **Rochester Mayo High School girls’ tennis team** won its fourth consecutive Minnesota State High School League (MSHSL) Class AAA team championship in October 2026, completing a dominant season and state tournament sweep.

			**2026 State Championship Results**:
			Team Title: Mayo defeated Edina 6-1 in the Class AAA championship match to capture their fourth straight state team title.

			**Singles Champion**: Senior Malea Diehn defeated teammate Aoife Loftus 6-3, 6-0 in the final.

			[Show More...](show-more)

			**Doubles Champions**: Eliana Elder and Grace Pickering won the Class AAA doubles title by defeating Edina’s Bella Loucks and Sophia Zeng 6-4, 6-3.

			The **Lake City High School girls’ tennis team** wrapped up an impressive 2026 season with a strong performance at the Class A State Tournament.

			Lake City beats Pequot Lakes in the Class A Consolation Championship 4-3.  The four wins came from all of Lake City’s singles matches.

			Thérèse Bauer and Rylee Thieren made it to the championship finals but ended up losing to Abbey Perry from Breck and Addie Berman 6-3, 6-2 in the Class A Doubles Championship, receiving 2nd place.

			**Congratulations to all players and coaches on a great season!** 🎾
			""" ),
		new(
			EventImport.ChristmasPartyTitle,
			new DateOnly( 2026, 12, 14 ),
			EventImport.ChristmasPartyDate,
			[ new( "Christmas-2026.jpg", MediaFolder.FlyersCode, EventImport.ChristmasPartyTitle, EventFlyer: true ) ],
			UpdateImageStyle.FlyerLink,
			FlyerShowPercent: 100,
			Promotes: ( EventImport.ChristmasPartyTitle, EventImport.ChristmasPartyDate ) )
	];

	/// <summary>What's New's order as Terry dragged it; an update not named keeps the import's order after these.</summary>
	private static readonly string[] order =
	[
		EventImport.ChristmasPartyTitle,
		"State Champs!!!!",
		"APD Drop Ins",
		"Court Reservations",
		"Fall Shout Out!",
		"Legend Alert!",
		"Free Adult Beginner/Advanced Beginner Lessons",
		"Rochester City Championships",
		"Adult Doubles Tournament",
		"Members Daytime Play Package"
	];

	/// <summary>Adds Terry's items after <see cref="UpdateImport"/> has added the source's, then puts every update in Terry's order.</summary>
	public static void Import( string photosPath, string flyersPath, string dataPath, RtcDbContext db, ImportReport report )
	{
		var media = report.Table( "MediaFile (What's New photos)", sourceRows: fromTerry.Sum( a => a.Images.Length ) + 1, "Folder", "FileName", "Caption", "FilePath", "ThumbPath", "Stored size", "UploadedAt" );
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
				IsFeatured = added.Featured,
				ShowAsBanner = added.Banner is not null,
				BannerText = added.Banner?.Text,
				BannerLinkText = added.Banner?.LinkText,
				BannerLinkUrl = added.Banner?.LinkUrl,
				ImageShownAs = added.ShownAs,
				FlyerShowPercent = added.FlyerShowPercent,
				Sort = ++sort
			};

			var photoSort = 0;
			foreach ( var image in added.Images )
			{
				var file = MediaImport.AddFile( image.File, folders[ image.FolderCode ], image.Caption, image.EventFlyer ? flyersPath : photosPath, dataPath, db, media );
				file.Focus = image.Focus;
				row.Photos.Add( new Photo { MediaFile = file, List = PhotoList.Update, Sort = ++photoSort, Active = true } );
			}

			db.Updates.Add( row );
			if ( added.Promotes is { } promoted )
			{
				table.Moved( where, $"{promoted.Title} {promoted.FirstDate:yyyy-MM-dd}", "Seeded as an event promotion" );
			}
			else
			{
				table.Moved( where, "(entered on the site)", "Kept from Terry's database so a re-import doesn't lose it (Terry, 2026-11-27)" );
			}
			table.Row( row.Title, $"{row.ShowFrom:yyyy-MM-dd}", $"{row.ShowUntil:yyyy-MM-dd}", linked?.Event.Title, row.ImageShownAs );
		}

		MediaImport.AddFile( Rtc.Web.Pages.Courts.CourtsModel.RainPlanImage, folders[ MediaFolder.MiscCode ], null, flyersPath, dataPath, db, media );
		table.Moved( Rtc.Web.Pages.Courts.CourtsModel.RainPlanImage, "Rain Plan", "Media only: Home's Rain Plan box shows it (Terry, 2026-12-15)" );

		var party = db.EventOccurrences.Local.Single( o => o.Event.Title == EventImport.ChristmasPartyTitle && o.FirstDate == EventImport.ChristmasPartyDate );
		party.Image = MediaImport.AddFile( "Christmas-2026.Thumb.jpg", folders[ MediaFolder.FlyersCode ], EventImport.ChristmasPartyTitle, flyersPath, dataPath, db, media );
		table.Moved( "Christmas-2026.Thumb.jpg", EventImport.ChristmasPartyTitle, "The party's thumbnail (Terry, 2026-12-14)" );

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
