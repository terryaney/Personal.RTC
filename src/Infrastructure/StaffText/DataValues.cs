using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin;

namespace Rtc.Web.Infrastructure;

/// <summary>The values staff text can show by name (<c>{site}.{list}.{row}.{field}</c>), and where texts use them.</summary>
public static class DataValues
{
	/// <summary>The list names a price group's Data Value Key can't take.</summary>
	public static readonly IReadOnlyList<string> ReservedGroupKeys = [ "dues", "rates", "site", "season", "program", AdminSite.Indoor, AdminSite.Outdoor ];

	public const string KeyPattern = "^[a-z0-9]+(-[a-z0-9]+)*$";
	public const string KeyChars = "Use up to 50 lowercase letters, numbers and hyphens";
	public const string SiteKeyRule = $"{KeyChars}, unique to this site, or leave it blank.";

	public static string? SeasonPrefix( string site, string? key ) => key is null ? null : $"{site}.season.{key}.";

	/// <returns>The season each key names: the one covering <paramref name="today"/>, else the next to start, else the last to end.</returns>
	public static IEnumerable<SiteSeason> ByKey( IEnumerable<SiteSeason> seasons, DateOnly today ) =>
		seasons.Where( s => s.Key is not null )
			.GroupBy( s => s.Key )
			.Select( g => g.FirstOrDefault( s => s.FirstDate <= today && s.LastDate >= today )
				?? g.Where( s => s.FirstDate > today ).MinBy( s => s.FirstDate )
				?? g.MaxBy( s => s.LastDate )! )
			.OrderBy( s => s.FirstDate );
	public static string? ProgramPrefix( string site, string? key ) => key is null ? null : $"{site}.program.{key}.";
	public static string? LevelPrefix( string? programPrefix, string? key ) => programPrefix is null || key is null ? null : $"{programPrefix}level.{key}.";

	public enum ValueKind { Text, Money, Percent, Date, Number }

	/// <param name="Group">The heading it's listed under, e.g. "Indoor Rates".</param>
	/// <param name="Text">What the text shows; null when blank right now.</param>
	/// <param name="Raw">For code: decimal dollars (Money), decimal (Percent), DateOnly, int (Number) or the text; null when blank.</param>
	public sealed record Value( string Name, string Group, string Label, string? Text, ValueKind Kind, object? Raw );

	/// <param name="Kind">"Page Text", "What's New", "Event", "Razor Page", "Code" or a public page's title.</param>
	/// <param name="Name">The text's block ("Indoor › Court Time"), the update's title, the file's name or the public page's URL.</param>
	/// <param name="Detail">Where in it, e.g. "Line 4"; null for a page text.</param>
	/// <param name="Markdown">The page text's saved body; null for code.</param>
	public sealed record UseLocation( string Id, string Kind, string Name, string? Detail, string? Markdown, CodeBlock? Code )
	{
		/// <summary>The card header, e.g. "Page Text · Indoor › Court Time" or "Razor Page · _CourtTime.cshtml · Line 4".</summary>
		public string Title => Detail is null ? $"{Kind} · {Name}" : $"{Kind} · {Name} · {Detail}";
	}

	/// <param name="File">Relative to the project.</param>
	/// <param name="Lines">The line numbers in the block that use a value.</param>
	/// <param name="Code">The block's lines as written, from <paramref name="FirstLine"/>.</param>
	public sealed record CodeBlock( string File, int FirstLine, IReadOnlyList<int> Lines, IReadOnlyList<string> Code );

	public sealed record Use( string Name, UseLocation Location );

	// Must stay above codeLocations, whose initializer reads it.
	private static readonly Dictionary<string, (string Title, string Url)> publicPages = new( StringComparer.Ordinal )
	{
		[ "Pages/Home/Index.cshtml" ] = ( "Home", "/" )
	};

	private static readonly UseLocation[] codeLocations = [ .. CodeValueUses.Blocks.Select( CodeLocation ) ];

	/// <summary>Every value in both sites, in the order the editor lists them.</summary>
	public static async Task<IReadOnlyList<Value>> LoadAsync( RtcDbContext db )
	{
		var today = ClubTime.Today( TimeProvider.System );
		var sites = await db.Sites.AsNoTracking().OrderBy( s => s.Id ).ToListAsync();
		var seasons = await db.SiteSeasons.AsNoTracking().Where( s => s.Key != null || s.LastDate >= today ).OrderBy( s => s.FirstDate ).ToListAsync();
		var programs = await db.SitePrograms.AsNoTracking().Where( p => !p.IsDeleted && p.Key != null ).OrderBy( p => p.Group ).ThenBy( p => p.Sort )
			.Select( p => new { p.SiteId, p.Key, p.Name, p.MediumName, p.ShortName, p.Lede, p.PriceCents, p.PublicPriceCents, p.PriceUnit, p.Membership, p.Levels } )
			.ToListAsync();
		var dues = await db.MembershipDues.AsNoTracking().Where( d => d.Key != null ).OrderBy( d => d.Sort ).ToListAsync();
		var rates = await db.CourtRates.AsNoTracking().Where( r => !r.IsDeleted && r.Key != null ).OrderBy( r => r.Sort ).ToListAsync();
		var groups = await db.PriceGroups.AsNoTracking().Where( g => g.Key != null ).OrderBy( g => g.Code != null ).ThenBy( g => g.Sort ).ToListAsync();
		var groupIds = groups.Select( g => g.Id ).ToList();
		var items = await db.PriceItems.AsNoTracking().Where( i => i.Key != null && groupIds.Contains( i.PriceGroupId ) ).OrderBy( i => i.Sort ).ToListAsync();
		var values = new List<Value>();

		void AddText( string name, string group, string label, string? text ) => values.Add( new( name, group, label, text, ValueKind.Text, text ) );
		void AddMoney( string name, string group, string label, int? cents ) => values.Add( new( name, group, label, Money( cents ), ValueKind.Money, cents / 100m ) );
		void AddDate( string name, string group, string label, DateOnly? date ) => values.Add( new( name, group, label, Date( date ), ValueKind.Date, date ) );
		void AddNumber( string name, string group, string label, int? number ) => values.Add( new( name, group, label, number?.ToString( CultureInfo.InvariantCulture ), ValueKind.Number, number ) );

		foreach ( var site in sites )
		{
			var place = SiteLabel( site.Code );
			var heading = $"{place} Site";
			var prefix = $"{site.Code}.site.";

			AddMoney( $"{prefix}guest-fee", heading, "Guest Fee", site.GuestFeeCents );
			AddMoney( $"{prefix}ball-machine-fee", heading, "Ball Machine Fee", site.BallMachineFeeCents );
			AddMoney( $"{prefix}processing-fee", heading, "Processing Fee", site.MembershipProcessingFeeCents );
			AddMoney( $"{prefix}cancel-fee", heading, "Cancellation Fee", site.MembershipCancelFeeCents );
			values.Add( new( $"{prefix}prepay-discount", heading, "Prepay Discount",
				site.PrepayDiscountPercent is { } percent ? $"{percent.ToString( "0.##", CultureInfo.InvariantCulture )}%" : null,
				ValueKind.Percent, site.PrepayDiscountPercent
			) );
			AddDate( $"{prefix}programs-start", heading, "Programs Start", site.ProgramsStart );
			AddDate( $"{prefix}registration-opens", heading, "Registration Opens", site.RegistrationOpens );
			AddDate( $"{prefix}registration-closes", heading, "Registration Closes", site.RegistrationCloses );
			values.Add( new( $"{prefix}booking-window", heading, "Public Booking Window",
				site.BookingWindowDays == 1 ? "1 day" : $"{site.BookingWindowDays} days",
				ValueKind.Number, site.BookingWindowDays
			) );
			values.Add( new( $"{prefix}max-active-bookings", heading, "Max Active Public Bookings",
				site.MaxActivePublicBookings.ToString( CultureInfo.InvariantCulture ), ValueKind.Number, site.MaxActivePublicBookings
			) );

			var siteSeasons = seasons.Where( s => s.SiteId == site.Id ).ToList();
			var currentSeason = siteSeasons.LastOrDefault( s => s.FirstDate <= today && s.LastDate >= today )
				?? siteSeasons.FirstOrDefault( s => s.FirstDate > today );
			AddNumber( $"{prefix}ball-machines", heading, "Ball Machines", currentSeason?.BallMachineCount );
			AddText( $"{prefix}phone", heading, "Phone", site.Phone );

			foreach ( var season in ByKey( siteSeasons, today ) )
			{
				var name = SeasonPrefix( site.Code, season.Key )!;
				var group = $"{place} Seasons";
				AddDate( $"{name}first-day", group, $"{season.Name} · First Day", season.FirstDate );
				AddDate( $"{name}last-day", group, $"{season.Name} · Last Day", season.LastDate );
				AddNumber( $"{name}ball-machines", group, $"{season.Name} · Ball Machines", season.BallMachineCount );
				AddText( $"{name}note", group, $"{season.Name} · Note", season.Note );
			}

			foreach ( var program in programs.Where( p => p.SiteId == site.Id ) )
			{
				var name = ProgramPrefix( site.Code, program.Key )!;
				var group = $"{place} › {program.Name}";
				AddMoney( $"{name}price", group, "Price", program.PriceCents );
				AddMoney( $"{name}public-price", group, "Public Price", program.PublicPriceCents );
				AddText( $"{name}per", group, "Per", program.PriceUnit );
				AddText( $"{name}membership", group, "Membership", program.Membership == ProgramMembership.Required ? "Required" : "Not Required" );
				AddText( $"{name}name", group, "Name", program.Name );
				AddText( $"{name}name-medium", group, "Medium Name", program.MediumName );
				AddText( $"{name}name-short", group, "Short Name", program.ShortName );
				AddText( $"{name}description", group, "Description", program.Lede );

				foreach ( var level in program.Levels )
				{
					if ( LevelPrefix( name, level.DataValueKey ) is not { } levelName ) continue;
					AddText( $"{levelName}name", group, $"{level.Name} · Name", level.Name );
					AddText( $"{levelName}name-medium", group, $"{level.Name} · Medium Name", level.MediumName );
					AddText( $"{levelName}name-short", group, $"{level.Name} · Short Name", level.ShortName );
					AddText( $"{levelName}description", group, $"{level.Name} · Description", level.Description );
				}
			}

			foreach ( var due in dues.Where( d => d.SiteId == site.Id ) )
			{
				var name = $"{site.Code}.dues.{due.Key}";
				var group = $"{place} Dues";
				AddText( $"{name}.label", group, $"{due.Label} · Membership", due.Label );
				AddMoney( $"{name}.price", group, $"{due.Label} · Price", due.PriceCents );
				AddText( $"{name}.period", group, $"{due.Label} · Charged", due.Period == MembershipPeriod.Month ? "per month" : "per season" );
			}

			foreach ( var rate in rates.Where( r => r.SiteId == site.Id ) )
			{
				var name = $"{site.Code}.rates.{rate.Key}";
				var group = $"{place} Rates";
				AddText( $"{name}.name", group, $"{rate.Name} · Name", rate.Name );
				AddMoney( $"{name}.hourly", group, $"{rate.Name} · Per Hour", rate.HourlyCents );
				AddMoney( $"{name}.purchase", group, $"{rate.Name} · Purchase", rate.PurchaseCents );
				AddText( $"{name}.price-note", group, $"{rate.Name} · Price Note", rate.PriceNote );
				AddText( $"{name}.times", group, $"{rate.Name} · Times", rate.Windows.Count == 0 ? null : string.Join( "; ", rate.Windows ) );

				foreach ( var ( day, dayName ) in RateWindow.Week )
				{
					var hours = rate.Windows.Where( w => w.Days.HasFlag( day ) ).Select( w => w.Hours() ).ToList();
					AddText( $"{name}.times.{dayName.ToLowerInvariant()}", group, $"{rate.Name} · Times on {dayName}", hours.Count == 0 ? null : string.Join( "; ", hours ) );
				}

				var days = rate.Windows.Aggregate( RateDays.None, ( all, w ) => all | w.Days );
				AddText( $"{name}.days", group, $"{rate.Name} · Days", days == RateDays.None ? null : RateWindow.DayList( days ) );
				AddText( $"{name}.days-full", group, $"{rate.Name} · Days, Full Names", days == RateDays.None ? null : RateWindow.DayList( days, full: true ) );
				AddDate( $"{name}.from", group, $"{rate.Name} · Available From", rate.AvailableFrom );
				AddDate( $"{name}.until", group, $"{rate.Name} · Available Until", rate.AvailableUntil );
			}

			foreach ( var priceGroup in groups.Where( g => g.SiteId == site.Id ) )
			{
				var name = $"{site.Code}.{priceGroup.Key}";
				var group = $"{place} › {priceGroup.Name}";
				AddText( $"{name}.name", group, "Group Name", priceGroup.Name );

				foreach ( var item in items.Where( i => i.PriceGroupId == priceGroup.Id ) )
				{
					AddText( $"{name}.{item.Key}.label", group, $"{item.Label} · Item", item.Label );
					AddMoney( $"{name}.{item.Key}.price", group, $"{item.Label} · Price", item.PriceCents );
					AddText( $"{name}.{item.Key}.note", group, $"{item.Label} · Note", item.Note );
				}
			}
		}

		return values;
	}

	public static Dictionary<string, string?> ByName( IEnumerable<Value> values ) =>
		values.ToDictionary( v => v.Name, v => v.Text, StringComparer.OrdinalIgnoreCase );

	/// <summary>Every token used in a saved text, with the text's name, and every name site code uses (from the build's scan).</summary>
	public static async Task<IReadOnlyList<Use>> LoadUsesAsync( RtcDbContext db )
	{
		// Staff texts are never drafted, so a draft request reads them from live, where staff keep editing them; only the draft site's program, rate and price group texts come from the draft.
		if ( db.DraftSite is { } draftSite )
		{
			await using var live = db.OpenLive();
			var liveUses = await LoadUsesAsync( live );
			string[] drafted = [ $"program:{draftSite}:", $"rate:{draftSite}:", $"group:{draftSite}:" ];
			return
			[
				.. liveUses.Where( u => !drafted.Any( d => u.Location.Id.StartsWith( d, StringComparison.Ordinal ) ) ),
				.. await ProgramUsesAsync( db, draftSite ),
				.. await RateUsesAsync( db, draftSite ),
				.. await GroupUsesAsync( db, draftSite )
			];
		}

		var texts = await db.PageTexts.AsNoTracking()
			.Where( t => t.Body != "" )
			.Select( t => new { t.Page, t.BlockKey, t.Body, SiteCode = t.Site == null ? null : t.Site.Code } )
			.ToListAsync();
		var updates = await db.Updates.AsNoTracking()
			.Where( u => u.Body != null && u.Body != "" )
			.Select( u => new { u.Id, Title = u.EventOccurrence != null ? u.EventOccurrence.Event.Title : u.Title, Body = u.Body! } )
			.ToListAsync();
		var events = await db.EventOccurrences.AsNoTracking()
			.Where( o => !o.Event.IsDeleted && ( o.Body != null || o.ClosingSummary != null ) )
			.Select( o => new { o.Id, o.Event.Title, o.FirstDate, o.LastDate, o.Body, o.ClosingSummary } )
			.ToListAsync();
		var pros = await db.Pros.AsNoTracking()
			.Where( p => p.Bio != null && p.Bio != "" )
			.Select( p => new { p.Id, p.Name, Bio = p.Bio! } )
			.ToListAsync();
		var notifications = await db.Notifications.AsNoTracking().ToListAsync();
		var siteCodes = await db.Sites.AsNoTracking().Select( s => s.Code ).ToListAsync();

		IEnumerable<string> FullNames( string name ) =>
			siteCodes.Any( code => name.StartsWith( $"{code}.", StringComparison.OrdinalIgnoreCase ) ) ? [ name ] : siteCodes.Select( code => $"{code}.{name}" );

		return
		[
			.. texts.SelectMany( t =>
			{
				var location = new UseLocation(
					$"text:{t.SiteCode}:{t.Page}:{t.BlockKey}",
					"Page Text",
					$"{( t.SiteCode is null ? "Club" : SiteLabel( t.SiteCode ) )} › {PageBlocks.Find( t.Page, t.BlockKey )?.Title ?? t.BlockKey}",
					null,
					t.Body,
					null
				);

				return StaffText.TokenNames( t.Body ).Distinct().Select( name => new Use( name, location ) );
			} ),
			.. updates.SelectMany( u =>
			{
				var location = new UseLocation( $"update:{u.Id}", WhatsNewKind, u.Title, null, u.Body, null );

				return StaffText.TokenNames( u.Body ).Distinct().Select( name => new Use( name, location ) );
			} ),
			.. events.SelectMany( e =>
			{
				var dates = Pages.Admin.Events.EventDates.Text( e.FirstDate, e.LastDate );
				var title = dates == "" ? e.Title : $"{e.Title} · {dates}";
				var body = new UseLocation( $"occurrence:{e.Id}", EventKind, title, null, e.Body, null );
				var summary = new UseLocation( $"occurrence:{e.Id}:summary", EventKind, title, "Closing Summary", e.ClosingSummary, null );
				return StaffText.TokenNames( e.Body ).Distinct().Select( name => new Use( name, body ) )
					.Concat( StaffText.TokenNames( e.ClosingSummary ).Distinct().Select( name => new Use( name, summary ) ) );
			} ),
			.. pros.SelectMany( p =>
			{
				var location = new UseLocation( $"pro:{p.Id}", ProKind, p.Name, "Bio", p.Bio, null );
				return StaffText.TokenNames( p.Bio ).Distinct().Select( name => new Use( name, location ) );
			} ),
			.. notifications.SelectMany( n =>
			{
				var markdown = string.Join( "\n\n", new[] { n.Intro, n.Closing }.Where( t => !string.IsNullOrWhiteSpace( t ) ) );
				var location = new UseLocation( $"notification:{n.Kind}", NotificationUseKind, NotificationTexts.For( n.Kind ).Title, null, markdown, null );
				return StaffText.TokenNames( $"{n.Subject}\n{n.Intro}\n{n.Closing}" ).Distinct().Select( name => new Use( name, location ) );
			} ),
			.. CodeValueUses.All.SelectMany( use => FullNames( use.Name ).Select( name => new Use( name, codeLocations[ use.Block ] ) ) ),
			.. await ProgramUsesAsync( db ),
			.. await RateUsesAsync( db ),
			.. await GroupUsesAsync( db )
		];
	}

	public const string ProShopKind = "Pro Shop";

	/// <param name="siteCode">Only this site's groups; null for every site.</param>
	private static async Task<IReadOnlyList<Use>> GroupUsesAsync( RtcDbContext db, string? siteCode = null )
	{
		var groups = await db.PriceGroups.AsNoTracking()
			.Where( g => g.Body != null && g.Body != "" && ( siteCode == null || g.Site.Code == siteCode ) )
			.Select( g => new { g.Id, g.Name, SiteCode = g.Site.Code, Body = g.Body! } )
			.ToListAsync();

		return
		[
			.. groups.SelectMany( g =>
			{
				var location = new UseLocation( $"group:{g.SiteCode}:{g.Id}", ProShopKind, $"{SiteLabel( g.SiteCode )} › {g.Name}", null, g.Body, null );
				return StaffText.TokenNames( g.Body ).Distinct().Select( name => new Use( name, location ) );
			} )
		];
	}

	public const string RateKind = "Court Rate";

	/// <param name="siteCode">Only this site's rates; null for every site.</param>
	private static async Task<IReadOnlyList<Use>> RateUsesAsync( RtcDbContext db, string? siteCode = null )
	{
		var rates = await db.CourtRates.AsNoTracking()
			.Where( r => !r.IsDeleted && r.Description != null && r.Description != "" && ( siteCode == null || r.Site.Code == siteCode ) )
			.Select( r => new { r.Id, r.Name, SiteCode = r.Site.Code, Description = r.Description! } )
			.ToListAsync();

		return
		[
			.. rates.SelectMany( r =>
			{
				var location = new UseLocation( $"rate:{r.SiteCode}:{r.Id}", RateKind, $"{SiteLabel( r.SiteCode )} › {r.Name}", "Description", r.Description, null );
				return StaffText.TokenNames( r.Description ).Distinct().Select( name => new Use( name, location ) );
			} )
		];
	}

	public const string ProgramKind = "Program";

	/// <param name="siteCode">Only this site's programs; null for every site.</param>
	/// <returns>The uses in programs' texts: Description, Take Note Lists, level descriptions and session notes, each its own location.</returns>
	private static async Task<IReadOnlyList<Use>> ProgramUsesAsync( RtcDbContext db, string? siteCode = null )
	{
		var programs = await db.SitePrograms.AsNoTracking()
			.Where( p => !p.IsDeleted && ( siteCode == null || p.Site.Code == siteCode ) )
			.Select( p => new { p.Id, p.Name, SiteCode = p.Site.Code, p.Lede, p.Notes, p.Levels, p.Schedules } )
			.ToListAsync();

		return
		[
			.. programs.SelectMany( p =>
			{
				var texts = new List<(string Part, string Detail, string? Markdown)>
				{
					( "lede", "Description", p.Lede ),
					( "notes", "Take Note List", p.Notes )
				};
				texts.AddRange( p.Levels.Select( l => ( $"level:{l.Key}", $"Level {l.Name}", l.Description ) ) );
				texts.AddRange( p.Schedules.Select( s => ( $"schedule:{s.Key}", $"{s.Name} Take Note List", s.TakeNote ) ) );
				texts.AddRange( p.Schedules.SelectMany( s => s.Sessions.Select( ( x, j ) => ( $"session:{s.Key}:{j}", $"{s.Name} › {x.Name} Notes", x.Notes ) ) ) );

				return texts.Where( t => !string.IsNullOrEmpty( t.Markdown ) ).SelectMany( t =>
				{
					var location = new UseLocation( $"program:{p.SiteCode}:{p.Id}:{t.Part}", ProgramKind, $"{SiteLabel( p.SiteCode )} › {p.Name}", t.Detail, t.Markdown, null );
					return StaffText.TokenNames( t.Markdown! ).Distinct().Select( name => new Use( name, location ) );
				} );
			} )
		];
	}

	public const string WhatsNewKind = "What's New";

	public const string EventKind = "Event";

	public const string ProKind = "Pro";

	public const string NotificationUseKind = "Notification";

	public const string ValueUsedNote ="Changing it changes what these show.";

	/// <returns>What the usage dialog says under the locations using a Data Value Key, which then can't change.</returns>
	public static string KeyLockedNote( IReadOnlyList<UseLocation> where ) =>
		"The key can't change while these use it." + ( where.Any( w => w.Code is not null ) ? " Ask Terry about the code uses." : "" );

	/// <returns>The locations using any token under <paramref name="prefix"/>, each once; empty when the prefix is null.</returns>
	public static IReadOnlyList<UseLocation> UsedUnder( IEnumerable<Use> uses, string? prefix ) =>
		prefix is null ? [] : UsedIn( uses, [ prefix ] );

	/// <param name="names">Full names; one ending in a dot matches every name under it.</param>
	/// <returns>The locations using any of <paramref name="names"/>, each once: page texts, then code in file and line order.</returns>
	public static IReadOnlyList<UseLocation> UsedIn( IEnumerable<Use> uses, IReadOnlyCollection<string> names ) =>
	[
		.. uses
			.Where( u => names.Any( n => n.EndsWith( '.' ) ? u.Name.StartsWith( n, StringComparison.OrdinalIgnoreCase ) : u.Name.Equals( n, StringComparison.OrdinalIgnoreCase ) ) )
			.Select( u => u.Location )
			.DistinctBy( l => l.Id )
			.OrderBy( l => l.Code is not null )
			.ThenBy( l => l.Code?.File, StringComparer.Ordinal )
			.ThenBy( l => l.Code?.FirstLine )
			.ThenBy( l => l.Title, StringComparer.Ordinal )
	];

	/// <summary>Call before changing the row's Key, so the prefix is the one saved texts use.</summary>
	/// <returns>The start every token of <paramref name="row"/> shares (e.g. <c>indoor.dues.family.</c>); null when it has no tokens.</returns>
	public static async Task<string?> PrefixAsync( RtcDbContext db, object row )
	{
		async Task<string> SiteCodeAsync( int siteId ) => await db.Sites.Where( s => s.Id == siteId ).Select( s => s.Code ).SingleAsync();

		switch ( row )
		{
			case MembershipDue { Key: { } key } due:
				return $"{await SiteCodeAsync( due.SiteId )}.dues.{key}.";
			case CourtRate { Key: { } key } rate:
				return $"{await SiteCodeAsync( rate.SiteId )}.rates.{key}.";
			case SiteSeason { Key: { } key } season:
				return SeasonPrefix( await SiteCodeAsync( season.SiteId ), key );
			case SiteProgram { Key: { } key } program:
				return ProgramPrefix( await SiteCodeAsync( program.SiteId ), key );
			case PriceGroup { Key: { } key } group:
				return $"{await SiteCodeAsync( group.SiteId )}.{key}.";
			case PriceItem { Key: { } key } item:
				var parent = await db.PriceGroups.Where( g => g.Id == item.PriceGroupId ).Select( g => new { g.Key, g.Site.Code } ).SingleAsync();
				return parent.Key is null ? null : $"{parent.Code}.{parent.Key}.{key}.";
			default:
				return null;
		}
	}

	/// <returns>The sentence a delete confirm adds for a row that's in use, with a leading space; empty when unused.</returns>
	public static string DeleteWarning( IReadOnlyList<UseLocation> where ) =>
		where.Count == 0 ? ""
		: where.Count == 1 ? $" It's used in 1 location: {where[ 0 ].Title}. It'll show nothing in its place."
		: $" It's used in {where.Count} locations: {string.Join( ", ", where.Select( w => w.Title ) )}. They'll show nothing in its place.";

	private static UseLocation CodeLocation( (string File, int FirstLine, int[] Lines, string Code) block, int index )
	{
		var lines = block.Lines.Length == 1 ? $"Line {block.Lines[ 0 ]}" : $"Lines {block.Lines[ 0 ]}-{block.Lines[ ^1 ]}";
		var code = new CodeBlock( block.File, block.FirstLine, block.Lines, block.Code.Split( '\n' ) );

		if ( publicPages.TryGetValue( block.File, out var page ) )
		{
			var detail = CodeValueUses.Blocks.Count( b => b.File == block.File ) > 1 ? lines : null;
			return new( $"code:{index}", page.Title, page.Url, detail, null, code );
		}

		var kind = block.File.EndsWith( ".cshtml", StringComparison.Ordinal ) || block.File.EndsWith( ".cshtml.cs", StringComparison.Ordinal ) ? "Razor Page" : "Code";

		return new( $"code:{index}", kind, Path.GetFileName( block.File ), lines, null, code );
	}

	private static string SiteLabel( string code ) => CultureInfo.InvariantCulture.TextInfo.ToTitleCase( code );

	/// <returns>"$24", or "$24.50" when there are cents; null when blank.</returns>
	public static string? Money( int? cents ) =>
		cents is not { } c ? null
		: c % 100 == 0 ? ( c / 100 ).ToString( "$#,0", CultureInfo.InvariantCulture )
		: ( c / 100m ).ToString( "$#,0.00", CultureInfo.InvariantCulture );

	private static string? Date( DateOnly? date ) => date?.ToString( "MMMM d, yyyy", CultureInfo.InvariantCulture );
}
