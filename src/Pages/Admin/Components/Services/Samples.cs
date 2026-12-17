using Rtc.Web.Infrastructure;
using Rtc.Web.Pages.Courts;
using Rtc.Web.Pages.Events;
using Rtc.Web.Pages.Home;
using Rtc.Web.Pages.Programs;
using Rtc.Web.Pages.Pros;
using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.Admin.Components;

/// <summary>The component sheet's made-up data; dates follow today, so Now and Today always show.</summary>
public static class Samples
{
	/// <summary>No staff values: sample text carries no tokens.</summary>
	public static readonly IReadOnlyDictionary<string, string?> Values = new Dictionary<string, string?>();

	public static IReadOnlyList<HomeHero.Panel> HeroPanels( DateOnly today ) =>
	[
		new( "indoor", "Indoor Site", true, "(507) 288-4851", "tel:+15072884851", "#", "Open today 8:00am-10:00pm",
			[
				new( 60, [ new( 3, 960, "4pm-5pm" ), new( 2, 990, "4:30pm-5:30pm" ), new( 1, 1020, "5pm-6pm" ) ] ),
				new( 90, [] )
			],
			"#", null, "2700 Country Club Road SW", [ $"Quickstart Session 3 runs {today.AddDays( -14 ):MMM d} - {today.AddDays( 7 ):MMM d}", $"JD & APD Session 2 runs {today.AddDays( -21 ):MMM d} - {today.AddDays( 35 ):MMM d}" ],
			Mine: [ SampleMine( "Reservation", today.AddDays( 1 ), "6pm-7:30pm" ), SampleMine( "Boot Camp", today.AddDays( 3 ), "8pm-9pm" ), SampleMine( "Private", today.AddDays( 4 ), "4pm-5pm" ), SampleMine( "Reservation", today.AddDays( 6 ), "7pm-8:30pm" ) ] ),
		new( "outdoor", "Outdoor Site", true, "(507) 281-6176", "tel:+15072816176", "#", "Open today 7:00am-9:00pm", [ new( 60, [] ), new( 90, [] ) ],
			"#", null, "Kutzky Park, 13th Ave. & 2nd St. NW", [] ),
		new( "outdoor", "Outdoor Site", false, "(507) 281-6176", "tel:+15072816176", "#", "Closed for the season · reopens May 16", [],
			null, new DateOnly( today.Year + 1, 5, 2 ), "Soldiers Field Park", [ "Season May 16 - Sep 15" ] )
	];

	private static MemberBookings.Mine SampleMine( string type, DateOnly date, string time ) =>
		new( 0, type, date.ToString( "ddd, MMM d", System.Globalization.CultureInfo.InvariantCulture ), time, "Court 4", null, [], false, null, false, "", type, false, "Indoor", "#", null );

	/// <summary>A made-up Indoor day, 8am to 10pm on six courts, for Court Availability's components.</summary>
	public static CourtDay Courts( DateOnly today )
	{
		static TimeOnly T( int hour, int minute = 0 ) => new( hour, minute );
		var id = 0;

		IEnumerable<PublicBookingView> Booking( BookingType type, string label, TimeOnly start, TimeOnly end, string? instructor, params int[] courts )
		{
			id++;
			return courts.Select( c => new PublicBookingView( id, type, c, start, end, label, instructor, type == BookingType.Closed ? "Net repair" : null ) );
		}

		return new CourtDay
		{
			Date = today,
			Hours = new SiteHours.Day( today, [ new SiteHours.Range( T( 8 ), T( 22 ) ) ], true ),
			Courts = [ 1, 2, 3, 4, 5, 6 ],
			Bookings =
			[
				.. Booking( BookingType.Program, "Senior Doubles", T( 9 ), T( 11 ), null, 1, 2, 3 ),
				.. Booking( BookingType.Reservation, "Reservation", T( 12 ), T( 13, 30 ), null, 1 ),
				.. Booking( BookingType.PrivateLesson, "Private Lesson", T( 12, 30 ), T( 13, 30 ), "Josh Heiden", 2 ),
				.. Booking( BookingType.Reservation, "Reservation", T( 15 ), T( 16, 30 ), null, 3 ),
				.. Booking( BookingType.Program, "Junior Development", T( 16 ), T( 18 ), null, 1, 2 ),
				.. Booking( BookingType.Program, "APD Big Dogs", T( 16, 30 ), T( 18 ), null, 5, 6 ),
				.. Booking( BookingType.Pct, "PCT Hanson group", T( 19 ), T( 20, 30 ), null, 5 ),
				.. Booking( BookingType.Closed, "Closed", T( 19 ), T( 22 ), null, 6 ),
				.. Booking( BookingType.Pct, "PCT", T( 20, 30 ), T( 22 ), null, 3 )
			]
		};
	}

	public static IReadOnlyList<WhatsNewBuilder.BannerLine> Banners() =>
	[
		new( "Indoor Session 3 begins January 4", "Registration is open now for every junior and adult program.", "Indoor Brochure (PDF)", "#", true ),
		new( "Courts 5 and 6 closed Saturday morning", "For the USTA league playoffs, 8:00am-1:00pm.", null, null, false )
	];

	public static ThisWeek.View Week( DateOnly today )
	{
		static TimeRange[] At( int start, int end ) => [ new() { Start = new( start / 100, start % 100 ), End = new( end / 100, end % 100 ) } ];

		IReadOnlyList<ThisWeek.Item>[] items =
		[
			[ new( "Junior Development", "4:00-7:30pm", Times: At( 1600, 1930 ) ), new( "Live Ball Games", "7:00-8:30pm", Times: At( 1900, 2030 ) ), new( "Senior Doubles", "9:00-11:00am", Times: At( 900, 1100 ) ) ],
			[ new( "Quickstart", "4:00-5:00pm", Times: At( 1600, 1700 ) ) ],
			[ new( "Closed 5:00-10:00pm", "Club holiday party", ThisWeek.ItemKind.Closure ), new( "Junior Development", "4:00-5:00pm", Times: At( 1600, 1700 ) ) ],
			[],
			[ new( "Adult Doubles Round Robin", "Adults · 6:00-9:00pm", ThisWeek.ItemKind.Event, Path: "~/events" ) ],
			[ new( "Junior Development", "Session 3 begins · 9:00am-2:00pm", Times: At( 900, 1400 ), Note: "Session 3 begins" ) ],
			[]
		];

		return new ThisWeek.View(
			$"{today:MMMM d} - {today.AddDays( 6 ):MMMM d}",
			"Indoor Site",
			[ .. items.Select( ( list, i ) => new ThisWeek.Day( today.AddDays( i ), i == 0, list ) ) ],
			[],
			[],
			new TimeOnly( 17, 15 )
		);
	}

	/// <param name="clubPhotos">The real Home Page photos, standing in for the updates' images.</param>
	public static WhatsNewBuilder.Section WhatsNew( IReadOnlyList<Home.IndexModel.ClubPhoto> clubPhotos, DateOnly today )
	{
		var starts = new DateOnly( today.Year, today.Month, 10 ).AddMonths( 1 );
		var pool = clubPhotos.Select( p => new PhotoViewer.Photo( p.Url, p.ThumbUrl, p.Caption ) ).ToList();
		PhotoViewer.Gallery? Images( string key, string title, int count ) =>
			pool.Count == 0 ? null : new( key, title, [ .. Enumerable.Range( 0, count ).Select( i => pool[ i % pool.Count ] ) ] );

		return new(
			new WhatsNewBuilder.Card( "Indoor Membership Special", "Membership · through December 31", "<p>Join before the new year and your first month is on us.</p>", "$99", "per month", null ),
			[
				new WhatsNewBuilder.Card( "June Shoe Sale", "Pro Shop · through June 30", "<p>Take 20% off all in-stock tennis shoes during June.</p>", null, null, null, Images( "kit-news-sale", "June Shoe Sale", 3 ) ),
				new WhatsNewBuilder.Card( "Rochester City Championships", null, "<p>Up to two events per player.</p>", null, null,
					new WhatsNewBuilder.EventDetails( starts.ToString( "MMMM" ), $"{starts.Day}-{starts.Day + 2}", "9:00am-5:00pm", "Juniors and Adults", "Outdoor Site", "$40 singles · $20 doubles", starts.AddDays( -2 ), "#", "<p>Parent/child round robin kicks off Friday night.</p>" ) ),
				new WhatsNewBuilder.Card( "Holiday Cup Flyer", "Indoor Site", "<p>Sign up at the front desk.</p>", null, null, null, Images( "kit-news-flyer", "Holiday Cup Flyer", 1 ), IsFlyer: pool.Count > 0 ),
				new WhatsNewBuilder.Card( "Halloween Tennis Party", null, "", null, null, null, Images( "kit-news-flyer-link", "Halloween Tennis Party", 2 ), IsFlyer: pool.Count > 0, LinkUrl: pool.Count > 0 ? "#kit-events" : null ),
				new WhatsNewBuilder.Card( "New Ball Machine", "Indoor Site", "<p>A second ball machine is ready to book with your court time.</p>", null, null, null )
			],
			[]
		);
	}

	/// <summary>A dues list: names that link nowhere.</summary>
	public static IReadOnlyList<PriceLine> Dues() =>
	[
		new( "Individual", null, "$36", "/month" ),
		new( "Junior", null, "$26", "/month" ),
		new( "Couple", null, "$54", "/month" ),
		new( "Family", null, "$58", "/month" ),
		new( "Senior, 65 and Up", null, "$30", "/month" )
	];

	/// <summary>Court Time &amp; Fees: lines with a detail under the name.</summary>
	public static IReadOnlyList<PriceLine> CourtFees() =>
	[
		new( "Court Time", null, "$24/hr", null, Detail: "Mon-Fri 8am-4pm" ),
		new( "Prime-Time", null, "$30/hr", null, Detail: "Mon-Fri 4pm-10pm, Sat, Sun 8am-10pm" ),
		new( "Visit Fee", null, "$10", null, Detail: "Non-members, per person" ),
		new( "Ball Machine", null, "Free", "/ $5 public", Detail: "With a member on the reservation" )
	];

	/// <summary>A site page's status line: open, closed today, and closed for the season pointing to the other site.</summary>
	public static IReadOnlyList<Sites.SiteToday.View> TodayStates() =>
	[
		new( true, "Open today", "8:00am-10:00pm", "#", null ),
		new( false, "Closed today · reopens tomorrow 8:00am", null, "#", null ),
		new( false, "Closed for the season", null, null, new( "Indoor Site", "#", "8:00am-10:00pm" ) )
	];

	/// <summary>Key facts with a line under each value, one a link.</summary>
	public static IReadOnlyList<KeyFacts.Fact> SiteFacts() =>
	[
		new( "Court Time", "$24-$30/hr", Note: "Non-members add $10" ),
		new( "Book a Court", "(507) 288-4851", "tel:+15072884851", "Up to 7 days ahead" ),
		new( "Membership", "From $26/month", Note: "Outdoor Site included" ),
		new( "Registration", "Open Now", Note: "See Indoor Programs", NoteHref: "#kit-site" )
	];

	/// <summary>Two seasons, the second covering today, one with split hours and closed days.</summary>
	public static IReadOnlyList<Sites.HoursTable.Season> Hours( DateOnly today )
	{
		SiteSeason[] seasons =
		[
			new() { Id = 1, SiteId = 1, Name = "Summer", FirstDate = today.AddDays( -170 ), LastDate = today.AddDays( -80 ) },
			new() { Id = 2, SiteId = 1, Name = "Sept-May", FirstDate = today.AddDays( -79 ), LastDate = today.AddDays( 190 ) }
		];

		static SeasonHours Open( int season, DayOfWeek day, int from, int until ) => new() { SeasonId = season, Weekday = day, Opens = new TimeOnly( from, 0 ), Closes = new TimeOnly( until, 0 ) };

		var weekdays = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday };
		List<SeasonHours> hours =
		[
			.. weekdays.SelectMany( d => new[] { Open( 1, d, 9, 12 ), Open( 1, d, 17, 21 ) } ),
			Open( 1, DayOfWeek.Friday, 9, 12 ),
			.. Enum.GetValues<DayOfWeek>().Select( d => Open( 2, d, 8, 22 ) )
		];

		return Sites.HoursTable.For( seasons, hours.ToLookup( h => h.SeasonId ), today );
	}

	/// <summary>A shop group: items with notes, a text-only row, a note in the price's place, twelve rows for three columns, and a note under the items.</summary>
	public static ServicePages.PriceGroups.Group ShopGroup() => new(
		0, null, "Stringing Services", "<p>Stringing with two different strings is charged for the more expensive string.</p>",
		[
			new( "Grommet Sets", null, "$15", null ),
			new( "New Grip", null, "$9.50", null ),
			new( "Stringing ONLY", null, "$20", null ),
			new( "Stringing ONLY Natural Gut", null, "$25", null ),
			new( "Stringing w/purchase of new racquet", null, "$15", null, Detail: "Any string except Gut" ),
			new( "Rush Order Overnight Stringing (within 48 hours)", null, "$5", null, Detail: "Additional, per racquet" ),
			new( "Express Stringing (within 24 hours)", null, "$10", null, Detail: "Additional, per racquet" ),
			new( "Same Day Stringing (in by 2pm done by 9pm)", null, "$15", null, Detail: "Additional, per racquet" ),
			new( "Re-grip with overgrip", null, "$3", null ),
			new( "Racquet consultation", null, "Free", null ),
			new( "Site rental", null, "Call for details", null, PriceIsText: true ),
			new( "A line of text with no price", null, null, null )
		],
		"$3",
		[]
	);

	/// <summary>A service group: text first, items, and two photos beside them.</summary>
	public static ServicePages.PriceGroups.Group ServiceGroup( IReadOnlyList<Home.IndexModel.ClubPhoto> photos ) => new(
		0, PriceGroup.PartiesCode, "Parties", "<p>The Indoor and Outdoor sites are great places for your next party: a birthday, a business outing or a get-together with friends.</p>",
		[ new( "Site rental", null, "Call for details", null, PriceIsText: true ) ],
		null,
		photos
	);

	/// <param name="current">Marks the second pro as the page's own, as a pro's page does.</param>
	public static IReadOnlyList<ProCard> Pros( IReadOnlyList<Home.IndexModel.ClubPhoto> photos, bool current = false ) =>
	[
		new( "Tim Butorac", "#kit-services", photos.ElementAtOrDefault( 0 )?.Url, "Director of Tennis" ),
		new( "A Pro Since 2002", "#kit-services", photos.ElementAtOrDefault( 1 )?.Url, "Since 2002", current ),
		new( "No Photo or Line", "#kit-services", null, null )
	];

	private const string Bio = """
		# Teaching Experience

		- Ten years, Rochester Tennis Connection
		- Assistant coach, a college women's team, two years
		- Summer camps for juniors, four years

		# Playing Experience

		- Four-year college varsity, #1 singles
		- Conference champion, singles and doubles
		- State high school doubles champion
		- Ranked in the section's 35s and 40s
		- USTA national team, 4.5 adults
		- Club champion three years running

		# Most Memorable Tennis Moment

		Winning a third-set tiebreak in the conference final, after saving two match points. See [the lessons page](/lessons) to play one.

		# Favorite Sayings

		> Watch the ball, then watch it some more.

		> Every point is a new point.
		""";

	/// <summary>A made-up Bio through the page's own split: a short list, a list long enough for two columns, a paragraph with a link, and two sayings.</summary>
	public static IReadOnlyList<ProBio.Section> BioSections() => ProBio.For( Bio, Values, "" );

	/// <summary>Our Pros rows: Teaching Experience from the made-up Bio, a role and no section, and neither with no photo.</summary>
	public static IReadOnlyList<ProCards.Row> ProRows( IReadOnlyList<Home.IndexModel.ClubPhoto> photos ) =>
	[
		new( new( "Tim Butorac", "#kit-pros", photos.ElementAtOrDefault( 0 )?.Url, "Director of Tennis" ), ProBio.Teaching( BioSections() ) ),
		new( new( "A Pro Since 2002", "#kit-pros", photos.ElementAtOrDefault( 1 )?.Url, "Since 2002" ), null ),
		new( new( "No Photo or Line", "#kit-pros", null, null ), null )
	];

	/// <summary>A pro's band with a role and all three facts.</summary>
	public static ProProfile Profile( IReadOnlyList<Home.IndexModel.ClubPhoto> photos ) => new(
		new( "Kornelia “Korni” Staniszewska", "#kit-pros", photos.ElementAtOrDefault( 2 )?.Url, "Teaching Pro", true ),
		[ new( "Birthplace", "Tczew, Poland" ), new( "Resides", "Rochester, MN" ), new( "Education", "Augustana University, Sioux Falls, SD. 2019 B.A. Exercise Science" ) ]
	);

	/// <summary>What the sheet's Events entry shows, every piece built by the Events pages' own builders.</summary>
	public sealed record EventSheet(
		IReadOnlyList<EventTile> Tiles, IReadOnlyList<EventAlbum> Albums, EventBand Band, EventBand YearBand,
		PreviousYears Years, IReadOnlyList<PhotoViewer.Shot> Shots, PhotoViewer Viewer );

	/// <summary>Made-up events around today with the Home photos: tiles still to come (entries open, In N days, with times), on now with no set time, past with a summary and past with nothing;
	/// albums of seven, three and no photos; a band with a long cost and one for an earlier year; four Previous Years, one shown.</summary>
	public static EventSheet Events( IReadOnlyList<Home.IndexModel.ClubPhoto> clubPhotos, DateOnly today )
	{
		var pool = clubPhotos.Select( p => new PhotoViewer.Photo( p.Url, p.ThumbUrl, p.Caption ) ).ToList();
		IReadOnlyList<PhotoViewer.Photo> Pick( int count ) => pool.Count == 0 ? [] : [ .. Enumerable.Range( 0, count ).Select( i => pool[ i % pool.Count ] ) ];

		var indoor = Site( today );
		indoor.Address = "2700 Country Club Road SW\nRochester, MN 55902";
		var outdoor = new Site { Id = 2, Code = "outdoor", Name = "Outdoor Site", Address = "Kutzky Park, 13th Ave. & 2nd St. NW\nRochester MN, 55901" };

		Event Linked( string title, Site site, string? who ) => new() { Title = title, Slug = "#kit-events", Site = site, SiteId = site.Id, Who = who };
		EventOccurrence Occurrence( int id, int first, int last, string? summary = null ) =>
			new() { Id = id, FirstDate = today.AddDays( first ), LastDate = today.AddDays( last ), CostText = "TBD", ClosingSummary = summary, Body = "Round robin play, grouped by level, with pizza after." };
		EventList.Dated Date( Event linked, EventOccurrence occurrence, IReadOnlyList<PhotoViewer.Photo> photos, PhotoViewer.Photo? lead, bool isLatest = true ) =>
			EventList.For( linked, occurrence, photos, lead ?? photos.FirstOrDefault(), isLatest, Values, "", today );

		var city = Linked( "City Championships", outdoor, "Juniors and Adults" );
		var cityNow = Occurrence( 1, 9, 11 );
		cityNow.StartTime = new TimeOnly( 9, 0 );
		cityNow.EndTime = new TimeOnly( 17, 0 );
		cityNow.CostText = "$40 per player per singles event, $20 per player per doubles event";
		cityNow.EntryDeadline = today.AddDays( 7 );
		cityNow.EntryFormDocument = new Document { FileName = "Rochester_City_Tennis_Championships.pdf", Title = "Entry Form", FilePath = "" };
		var earlier = new[]
		{
			Date( city, Occurrence( 2, -365, -363, "A record turnout for the parent/child round robin, and the adult mixed final went to a third-set tiebreak. Thanks to everyone who played and watched." ), Pick( 7 ), null, false ),
			Date( city, Occurrence( 3, -730, -728 ), Pick( 2 ), null, false ),
			Date( city, Occurrence( 4, -1095, -1093, "Rain moved Saturday's matches indoors, and the finals finished outside on Sunday afternoon. Thanks to the Indoor Site staff for making room on short notice, to our volunteers, and to every player who waited out the weather with us." ), [], null, false ),
			Date( city, Occurrence( 5, -1460, -1458, "The first City Championships back at Kutzky Park." ), Pick( 3 ), null, false )
		};
		var cityLatest = Date( city, cityNow, Pick( 1 ), null );

		var iceCream = Occurrence( 6, 20, 20 );
		iceCream.StartTime = new TimeOnly( 13, 0 );
		iceCream.EndTime = new TimeOnly( 15, 0 );

		var tiles = new[]
		{
			cityLatest,
			Date( Linked( "Ice Cream Social", outdoor, "Juniors" ), iceCream, [], earlier[ 0 ].Photos.LastOrDefault() ),
			Date( Linked( "Family Day", indoor, "Everyone" ), Occurrence( 7, 0, 1 ), [], null ),
			Date( Linked( "Adult Doubles", outdoor, "Adults" ), Occurrence( 8, -20, -20, "A full draw in all three events and every team got its two matches, with the mixed final running past eight o'clock under the lights. Thanks to our volunteers at the desk." ), Pick( 3 ), null ),
			Date( Linked( "Junior Team Challenge", outdoor, "High School Players" ), Occurrence( 9, -40, -40 ), [], null )
		};

		var random = new Random( 26 );

		return new EventSheet(
			[ .. tiles.Select( d => EventTile.For( d, today ) ) ],
			[ .. new[] { earlier[ 0 ], earlier[ 3 ], earlier[ 2 ] }.Select( d => EventAlbum.For( d, random ) ) ],
			EventBand.ForEvent( cityLatest, today ),
			EventBand.ForYear( earlier[ 0 ], cityLatest, earlier[ 0 ].Photos.FirstOrDefault() ),
			PreviousYears.For( earlier, earlier[ 0 ], random ),
			[ .. earlier[ 0 ].Photos.Select( ( p, i ) => new PhotoViewer.Shot( earlier[ 0 ].GalleryKey, i, earlier[ 0 ].Photos.Count, p ) ) ],
			new PhotoViewer( [ .. earlier.Where( d => d.Photos.Count > 0 ).Select( d => d.Gallery ) ] )
		);
	}

	public static IReadOnlyList<LinkItem> Links() =>
	[
		new( "Pro Shop", "#kit-site" ),
		new( "Private Lessons", "#kit-site" ),
		new( "Indoor Brochure (PDF)", "#kit-site", true ),
		new( "Text that links nowhere", null )
	];

	/// <summary>Find a Program's Seniors &amp; More column: programs with units, then services "and up".</summary>
	public static IReadOnlyList<PriceLine> FindAProgram() =>
	[
		new( "Senior Drills", "#", "$12", "/visit" ),
		new( "Senior Social Doubles", "#", "Free", null ),
		new( "Private Lessons", "#", "$38", "and up" ),
		new( "Birthday Parties", "#", "$150", "and up" )
	];

	public static Site Site( DateOnly today ) => new()
	{
		Id = 1,
		Code = "indoor",
		Name = "Indoor Site",
		Phone = "(507) 288-4851",
		RegistrationOpens = today.AddDays( -30 )
	};

	public static SiteSeason Season( DateOnly today )
	{
		var first = new DateOnly( today.Month >= 9 ? today.Year : today.Year - 1, 9, 1 );
		return new SiteSeason { SiteId = 1, Name = "Indoor", FirstDate = first, LastDate = new DateOnly( first.Year + 1, 5, 31 ) };
	}

	/// <summary>Junior Development: four levels, two schedules (one with a special day), four sessions with today in the second.</summary>
	public static SiteProgram JuniorDevelopment( DateOnly today )
	{
		ProgramSession Session( int n, int from, int to, DateRange[]? skips = null, string? notes = null ) => new()
		{
			Name = $"Session {n}",
			Ranges = [ new DateRange { First = today.AddDays( from ), Last = today.AddDays( to ) } ],
			Skips = [ .. skips ?? [] ],
			Notes = notes
		};

		List<ProgramSession> sessions =
		[
			Session( 1, -84, -29 ),
			Session( 2, -21, 35, [ new DateRange { First = today.AddDays( 7 ), Last = today.AddDays( 13 ) } ], "Make-up day the Saturday after it ends." ),
			Session( 3, 42, 98 ),
			Session( 4, 105, 161 )
		];

		static TimeRange At( int h1, int m1, int h2, int m2 ) => new() { Start = new TimeOnly( h1, m1 ), End = new TimeOnly( h2, m2 ) };

		var weekdays = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday };
		var todayRow = weekdays.Contains( today.DayOfWeek ) ? today.DayOfWeek : DayOfWeek.Monday;
		var others = weekdays.Where( d => d != todayRow ).ToList();

		return new SiteProgram
		{
			Id = 2,
			SiteId = 1,
			Group = ProgramGroup.Junior,
			Slug = "junior-development",
			Name = "Junior Development",
			Lede = "Small-group lessons for players 8 to 18, grouped by level, building strokes, footwork and match play.",
			PriceCents = 14400,
			PublicPriceCents = 19400,
			PriceUnit = "9 Week Session",
			Notes = "- Rackets are free to borrow during class.\n- Players move up a level when their coach says they're ready.",
			Sort = 2,
			Active = true,
			Levels =
			[
				new() { Key = "red", Name = "Red Ball", MediumName = "Red", Description = "Ages 8-10. A short court and a slower ball." },
				new() { Key = "orange", Name = "Orange Ball", MediumName = "Orange", Description = "Ages 9-11. Three-quarter court, rallies and serves." },
				new() { Key = "green", Name = "Green Dot", MediumName = "Green", Description = "Full court with a softer ball, first match play." },
				new() { Key = "yellow", Name = "Yellow Ball", MediumName = "Yellow", Description = "Full court and ball; drills, points and doubles." }
			],
			Schedules =
			[
				new()
				{
					Name = "Weekday Evenings",
					TakeNote = "- **Saturday Afternoon Live** is $20 a visit, for Green and Yellow players.",
					Sessions = sessions,
					Hours =
					[
						new() { Days = [ todayRow ], Cells = [ new() { LevelKey = "red", Times = [ At( 16, 0, 17, 0 ) ] }, new() { LevelKey = "orange", Times = [ At( 17, 0, 18, 0 ) ] }, new() { LevelKey = "green", Times = [ At( 18, 0, 19, 30 ) ] } ] },
						new() { Days = [ .. others ], Cells = [ new() { LevelKey = "orange", Times = [ At( 16, 0, 17, 0 ) ] }, new() { LevelKey = "yellow", Times = [ At( 17, 0, 18, 30 ), At( 18, 30, 20, 0 ) ] } ] },
						new() { Days = [ DayOfWeek.Saturday ], Label = "Saturday Afternoon Live", Cells = [ new() { LevelKey = "green", Times = [ At( 13, 0, 15, 0 ) ] }, new() { LevelKey = "yellow", Times = [ At( 13, 0, 15, 0 ) ] } ] }
					]
				},
				new()
				{
					Name = "Saturdays",
					Sessions = sessions,
					Hours =
					[
						new() { Days = [ DayOfWeek.Saturday ], Cells = [ new() { LevelKey = "red", Times = [ At( 9, 0, 10, 0 ) ] }, new() { LevelKey = "orange", Times = [ At( 10, 0, 11, 0 ) ] }, new() { LevelKey = "green", Times = [ At( 11, 0, 12, 30 ) ] }, new() { LevelKey = "yellow", Times = [ At( 12, 30, 14, 0 ) ] } ] }
					]
				}
			]
		};
	}

	/// <summary>A drop-in: one level with no description and no sessions, so a season line and a Time column.</summary>
	public static SiteProgram LiveBall() => new()
	{
		Id = 5,
		SiteId = 1,
		Group = ProgramGroup.Adult,
		Slug = "live-ball-games",
		Name = "Live Ball Games",
		PriceCents = 1800,
		PublicPriceCents = 2800,
		PriceUnit = "Visit",
		Sort = 1,
		Active = true,
		Levels = [ new() { Key = "all", Name = "All Levels" } ],
		Schedules =
		[
			new()
			{
				Name = "Drop-In",
				Hours =
				[
					new() { Days = [ DayOfWeek.Monday, DayOfWeek.Wednesday ], Cells = [ new() { LevelKey = "all", Times = [ new() { Start = new TimeOnly( 19, 0 ), End = new TimeOnly( 20, 30 ) } ] } ] },
					new() { Days = [ DayOfWeek.Friday ], Cells = [ new() { LevelKey = "all", Times = [ new() { Start = new TimeOnly( 11, 30 ), End = new TimeOnly( 13, 0 ) } ] } ] }
				]
			}
		]
	};

	/// <summary>The juniors Junior Development's Also list shows, itself among them.</summary>
	public static IReadOnlyList<SiteProgram> Juniors( SiteProgram current ) =>
	[
		new() { Id = 1, SiteId = 1, Group = ProgramGroup.Junior, Slug = "quickstart", Name = "Quickstart", PriceCents = 9000, PriceUnit = "8 Week Session", Sort = 1, Active = true },
		current,
		new() { Id = 3, SiteId = 1, Group = ProgramGroup.Junior, Slug = "high-school-prep", Name = "High School Prep", MediumName = "HS Prep", PriceCents = 18000, PriceUnit = "Session", Sort = 3, Active = true }
	];
}
