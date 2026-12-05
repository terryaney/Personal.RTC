using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.History;
using Rtc.Web.Pages.Admin.Programs;

namespace Rtc.Web.Pages.Admin.Maintenance;

/// <summary>What a brochure file changes in a site's draft, its rows matched by name (never id); Apply saves the ticked changes as normal saves.</summary>
public sealed partial class BrochureChanges
{
	/// <param name="Id">The same for the same file and draft, so Apply can name the changes Process listed.</param>
	/// <param name="Section">The checklist section's title, which titles the change's History row.</param>
	/// <param name="Unsure">The AI's reasons for being unsure of this value; empty when it gave none.</param>
	/// <param name="Details">The whole list before and after, one row per day or session, for a schedule's sessions or weekly hours, which replace the draft's as a whole.</param>
	public sealed record Change( string Id, string Section, string Label, string Now, string New, IReadOnlyList<string> Unsure, IReadOnlyList<Pair>? Details )
	{
		internal object Row { get; init; } = null!;

		/// <summary>The row's name as the prompt lists it; empty for the site's own fields.</summary>
		internal string RowKey { get; init; } = "";

		/// <summary>The field's name in the file, e.g. "price".</summary>
		internal string Field { get; init; } = "";

		internal Action Apply { get; init; } = () => { };

		/// <summary>The page where staff can correct the value once it's applied.</summary>
		public Editor CorrectIn { get; init; } = null!;
	}

	/// <param name="Page">The Razor page, opened with the site, <paramref name="Id"/> and <paramref name="GroupId"/> when given.</param>
	/// <param name="Title">e.g. "Programs › Junior Development › Weekly Hours".</param>
	public sealed record Editor( string Page, string Title, int? Id = null, int? GroupId = null );

	/// <summary>One day's or session's line in the draft and in the brochure; null where only the other has it.</summary>
	public sealed record Pair( string? Before, string? After );

	public sealed record NotImported( string Section, string Label, string? Details, string? Suggestion );

	private sealed record Part( string Key, string Title, string FileName, string Page );

	private static readonly Part DetailsPart = new( "details", SiteDetails.IndexModel.Title, "Site Details", "/Admin/SiteDetails/Index" );
	private static readonly Part MembershipPart = new( "membership", Membership.IndexModel.Title, "Membership", "/Admin/Membership/Index" );
	private static readonly Part BookingPart = new( "booking", BookingDetails.IndexModel.Title, "Booking Details", "/Admin/BookingDetails/Index" );
	private static readonly Part ProShopPart = new( "proshop", ProShop.IndexModel.Title, "Pro Shop", "/Admin/ProShop/Index" );
	private static readonly Part ProgramsPart = new( "programs", Programs.IndexModel.Title, "Programs", "/Admin/Programs/Index" );
	private static readonly IReadOnlyList<Part> Parts = [ DetailsPart, ProShopPart, MembershipPart, BookingPart, ProgramsPart ];

	private const int MaxCents = 1_000_000;

	private readonly List<Change> changes = [];
	private readonly List<NotImported> unmatched = [];
	private readonly List<string> notMentioned = [];
	private readonly List<string> specialDays = [];
	private readonly List<string> notes = [];

	/// <summary>The editor of the row being compared, for its changes' <see cref="Change.CorrectIn"/>; null for the site's own fields.</summary>
	private Editor? rowEditor;

	private BrochureChanges( string siteName, BrochureFile.About? brochure )
	{
		SiteName = siteName;
		Brochure = brochure;
	}

	public string SiteName { get; }

	public BrochureFile.About? Brochure { get; }

	/// <summary>Set when the file doesn't say it's this site's brochure.</summary>
	public string? Warning { get; private set; }

	public IReadOnlyList<Change> Changes => changes;

	/// <summary>The AI's rows that matched nothing, then the rows and values it matched that the draft couldn't take.</summary>
	public IReadOnlyList<NotImported> Unmatched => unmatched;

	/// <summary>The draft's rows the brochure doesn't mention, e.g. "Booking Details: Weekday Play Package"; they're left as they are.</summary>
	public IReadOnlyList<string> NotMentioned => notMentioned;

	/// <summary>The draft's special days, which an import never changes or removes, for staff to check against the brochure.</summary>
	public IReadOnlyList<string> SpecialDays => specialDays;

	/// <summary>The AI's notes, and its unsure reasons for rows with no change.</summary>
	public IReadOnlyList<string> Notes => notes;

	/// <summary>How many of the file's values already match the draft.</summary>
	public int Same { get; private set; }

	/// <summary>Section titles in checklist order.</summary>
	public static IReadOnlyList<string> Sections => [ .. Parts.Select( p => p.Title ) ];

	/// <param name="draft">The site's draft; Apply needs the same context, since the changes hold its tracked rows.</param>
	public static async Task<BrochureChanges> CompareAsync( RtcDbContext draft, string siteCode, BrochureFile file )
	{
		var site = await draft.Sites.SingleAsync( s => s.Code == siteCode );
		var result = new BrochureChanges( site.Name.Replace( " Site", "" ), file.Brochure );

		result.CheckSite();
		result.CompareDetails( site, file.SiteDetails );
		await result.CompareMembershipAsync( draft, site, file.Membership );
		await result.CompareBookingDetailsAsync( draft, site, file.BookingDetails );
		await result.CompareProShopAsync( draft, site, file.ProShop );
		await result.CompareProgramsAsync( draft, site, file.Programs );
		result.AddAiUnmatched( file.Unmatched );
		result.AttachReview( file.Review );

		return result;
	}

	/// <summary>Saves the ticked changes to the draft, one History row per row and section, in one transaction.</summary>
	/// <returns>The changes saved.</returns>
	public async Task<IReadOnlyList<Change>> ApplyAsync( RtcDbContext draft, IReadOnlySet<string> ticked, string changedBy, DateTime changedAt )
	{
		var chosen = changes.Where( c => ticked.Contains( c.Id ) ).ToList();
		await using var transaction = await draft.Database.BeginTransactionAsync();

		// Saved after each group, so a Site row's next AddChanges sees only its own section's fields.
		foreach ( var group in chosen.GroupBy( c => ( c.Row, c.Section ) ) )
		{
			foreach ( var change in group )
			{
				change.Apply();
			}

			ContentHistoryWriter.AddChanges( draft, group.Key.Row, group.Key.Section, ItemNameOf( group.Key.Row ), changedBy, changedAt );
			await draft.SaveChangesAsync();
		}

		await transaction.CommitAsync();

		return chosen;
	}

	private static string? ItemNameOf( object row ) => row switch
	{
		MembershipDue due => due.Label,
		CourtRate rate => rate.Name,
		PriceItem item => item.Label,
		SiteProgram program => program.Name,
		_ => null
	};

	private void CheckSite()
	{
		var said = Brochure?.Site?.Trim();

		if ( string.IsNullOrEmpty( said ) )
		{
			Warning = $"The file doesn't say which site's brochure it's from. Check it's the {SiteName} brochure before applying.";
		}
		else if ( !said.Equals( SiteName, StringComparison.OrdinalIgnoreCase ) && !said.Equals( "Both", StringComparison.OrdinalIgnoreCase ) )
		{
			Warning = $"The AI says this is the {said} brochure, not {SiteName}. Check the file before applying.";
		}
	}

	private void CompareDetails( Site site, BrochureFile.SiteDetailsPart? file )
	{
		if ( file is null ) return;

		Text( DetailsPart, "", "phone", "Phone", site, site.Phone, file.Phone, v => site.Phone = v, Digits );
		Text( DetailsPart, "", "address", "Address", site, site.Address, file.Address?.ReplaceLineEndings( "\n" ), v => site.Address = v, LettersAndDigits );
	}

	private async Task CompareMembershipAsync( RtcDbContext draft, Site site, BrochureFile.MembershipPart? file )
	{
		var dues = await draft.MembershipDues.Where( d => d.SiteId == site.Id && !d.IsDeleted ).OrderBy( d => d.Sort ).ToListAsync();
		var mentioned = new HashSet<MembershipDue>();

		if ( file is not null )
		{
			Money( MembershipPart, "", "processingFee", "Processing Fee", site, site.MembershipProcessingFeeCents, file.ProcessingFee, v => site.MembershipProcessingFeeCents = v );
			Money( MembershipPart, "", "cancelFee", "Cancellation Fee", site, site.MembershipCancelFeeCents, file.CancelFee, v => site.MembershipCancelFeeCents = v );
			Percent( MembershipPart, "", "prepayDiscount", "Prepay Discount", site, site.PrepayDiscountPercent, file.PrepayDiscount, v => site.PrepayDiscountPercent = v );
			Money( MembershipPart, "", "guestFee", "Guest Fee", site, site.GuestFeeCents, file.GuestFee, v => site.GuestFeeCents = v );

			foreach ( var row in file.Dues ?? [] )
			{
				var due = Find( dues, d => d.Label, row.Match );

				if ( due is null )
				{
					NoRow( MembershipPart, "a due", row.Label ?? row.Match, $"{Show( row.Price )}{( row.Period is null ? "" : $" per {row.Period}" )}" );
					continue;
				}

				mentioned.Add( due );
				rowEditor = new Editor( "/Admin/Membership/Due", $"{MembershipPart.Title} › {due.Label}", due.Id );
				var label = $"Dues › {due.Label}";
				Text( MembershipPart, due.Label, "label", $"{label} · Name", due, due.Label, row.Label, v => due.Label = v!, Exact );
				Money( MembershipPart, due.Label, "price", $"{label} · Price", due, due.PriceCents, row.Price, v => due.PriceCents = v ?? 0 );

				if ( row.Period is not null )
				{
					if ( Enum.TryParse<MembershipPeriod>( row.Period.Trim(), true, out var period ) )
					{
						Offer( MembershipPart, due.Label, "period", $"{label} · Charged", due, due.Period == period, $"Per {due.Period}", $"Per {period}", () => due.Period = period );
					}
					else
					{
						Bad( MembershipPart, $"{label} · Charged", row.Period, "Dues are charged per Month or per Season." );
					}
				}
			}
		}

		rowEditor = null;
		notMentioned.AddRange( dues.Where( d => !mentioned.Contains( d ) ).Select( d => $"{MembershipPart.Title}: Dues › {d.Label}" ) );
	}

	private async Task CompareBookingDetailsAsync( RtcDbContext draft, Site site, BrochureFile.BookingDetailsPart? file )
	{
		var rates = await draft.CourtRates
			.Where( r => r.SiteId == site.Id && !r.IsDeleted && r.Kind != CourtRateKind.NoCharge && r.Kind != CourtRateKind.Custom )
			.OrderBy( r => r.Sort )
			.ToListAsync();
		var mentioned = new HashSet<CourtRate>();

		if ( file is not null )
		{
			Money( BookingPart, "", "ballMachineFee", "Ball Machine Fee", site, site.BallMachineFeeCents, file.BallMachineFee, v => site.BallMachineFeeCents = v );

			foreach ( var row in file.Rates ?? [] )
			{
				var rate = Find( rates, r => r.Name, row.Match );

				if ( rate is null )
				{
					NoRow( BookingPart, "a rate", row.Match, row.Hourly is null ? null : $"{Show( row.Hourly )} per hour" );
					continue;
				}

				mentioned.Add( rate );
				rowEditor = new Editor( "/Admin/BookingDetails/Rate", $"{BookingPart.Title} › {rate.Name}", rate.Id );
				CompareRate( rate, row );
			}
		}

		rowEditor = null;
		notMentioned.AddRange( rates.Where( r => !mentioned.Contains( r ) ).Select( r => $"{BookingPart.Title}: Rates › {r.Name}" ) );
	}

	private void CompareRate( CourtRate rate, BrochureFile.Rate row )
	{
		var label = $"Rates › {rate.Name}";
		var windows = rate.Kind is CourtRateKind.Standard or CourtRateKind.Prime or CourtRateKind.Promotion;
		var available = rate.Kind is CourtRateKind.Pct or CourtRateKind.Promotion;
		var purchase = rate.Kind is CourtRateKind.Promotion;

		Money( BookingPart, rate.Name, "hourly", $"{label} · Per Hour", rate, rate.HourlyCents, row.Hourly, v => rate.HourlyCents = v );

		if ( purchase )
		{
			Money( BookingPart, rate.Name, "purchase", $"{label} · Purchase Price", rate, rate.PurchaseCents, row.Purchase, v => rate.PurchaseCents = v );
			Text( BookingPart, rate.Name, "priceNote", $"{label} · Price Note", rate, rate.PriceNote, row.PriceNote, v => rate.PriceNote = v, Exact );
		}

		if ( windows && row.Times is { Count: > 0 } times )
		{
			var parsed = ParseWindows( times, out var problem );

			if ( parsed is null )
			{
				Bad( BookingPart, $"{label} · When", JsonSerializer.Serialize( times ), problem! );
			}
			else
			{
				Offer( BookingPart, rate.Name, "times", $"{label} · When", rate, SameJson( rate.Windows, parsed ), Windows( rate.Windows ), Windows( parsed ), () => rate.Windows = parsed );
			}
		}

		if ( available )
		{
			Date( BookingPart, rate.Name, "availableFrom", $"{label} · Available From", rate, rate.AvailableFrom, row.AvailableFrom, v => rate.AvailableFrom = v );
			Date( BookingPart, rate.Name, "availableUntil", $"{label} · Available Until", rate, rate.AvailableUntil, row.AvailableUntil, v => rate.AvailableUntil = v );
		}
	}

	private async Task CompareProShopAsync( RtcDbContext draft, Site site, BrochureFile.ProShopPart? file )
	{
		var groups = await draft.PriceGroups.Where( g => g.SiteId == site.Id && !g.IsDeleted ).OrderBy( g => g.Code != null ).ThenBy( g => g.Sort ).ToListAsync();
		var groupIds = groups.Select( g => g.Id ).ToList();
		var items = await draft.PriceItems.Where( i => groupIds.Contains( i.PriceGroupId ) && !i.IsDeleted ).OrderBy( i => i.Sort ).ToListAsync();
		var mentioned = new HashSet<object>();

		foreach ( var row in file?.Groups ?? [] )
		{
			var group = Find( groups, g => g.Name, row.Match );

			if ( group is null )
			{
				NoRow( ProShopPart, "a group", row.Match, row.Items is { Count: > 0 } list ? string.Join( "; ", list.Select( i => $"{i.Label ?? i.Match} {Show( i.Price )}" ) ) : null );
				continue;
			}

			mentioned.Add( group );
			var groupItems = items.Where( i => i.PriceGroupId == group.Id ).ToList();

			foreach ( var itemRow in row.Items ?? [] )
			{
				var item = Find( groupItems, i => i.Label, itemRow.Match );

				if ( item is null )
				{
					NoRow( ProShopPart, $"an item in {group.Name}", $"{group.Name} › {itemRow.Label ?? itemRow.Match}", Show( itemRow.Price ) );
					continue;
				}

				mentioned.Add( item );
				rowEditor = new Editor( "/Admin/ProShop/Item", $"{ProShopPart.Title} › {group.Name} › {item.Label}", item.Id, group.Id );
				var label = $"{group.Name} › {item.Label}";
				var key = $"{group.Name} › {item.Label}";
				Text( ProShopPart, key, "label", $"{label} · Name", item, item.Label, itemRow.Label, v => item.Label = v!, Exact );
				Money( ProShopPart, key, "price", $"{label} · Price", item, item.PriceCents, itemRow.Price, v => item.PriceCents = v );
				Text( ProShopPart, key, "note", $"{label} · Note", item, item.Note, itemRow.Note, v => item.Note = v, Exact );
			}

			notMentioned.AddRange( groupItems.Where( i => !mentioned.Contains( i ) ).Select( i => $"{ProShopPart.Title}: {group.Name} › {i.Label}" ) );
		}

		rowEditor = null;
		notMentioned.AddRange( groups.Where( g => !mentioned.Contains( g ) ).Select( g => $"{ProShopPart.Title}: {g.Name}" ) );
	}

	private async Task CompareProgramsAsync( RtcDbContext draft, Site site, BrochureFile.ProgramsPart? file )
	{
		var programs = ( await draft.SitePrograms.Where( p => p.SiteId == site.Id && !p.IsDeleted ).ToListAsync() )
			.OrderBy( p => p.Group )
			.ThenBy( p => p.Sort )
			.ToList();
		var mentioned = new HashSet<SiteProgram>();

		if ( file is not null )
		{
			Date( ProgramsPart, "", "programsStart", "Programs Start", site, site.ProgramsStart, file.ProgramsStart, v => site.ProgramsStart = v );
			Date( ProgramsPart, "", "registrationOpens", "Registration Opens", site, site.RegistrationOpens, file.RegistrationOpens, v => site.RegistrationOpens = v );
			Date( ProgramsPart, "", "registrationCloses", "Registration Closes", site, site.RegistrationCloses, file.RegistrationCloses, v => site.RegistrationCloses = v );

			foreach ( var row in file.Programs ?? [] )
			{
				var program = Find( programs, p => p.Slug, row.Match );

				if ( program is null )
				{
					NoRow( ProgramsPart, "a program", row.Match, row.Price is null ? null : $"{Show( row.Price )}{( row.PriceUnit is null ? "" : $" per {row.PriceUnit}" )}" );
					continue;
				}

				mentioned.Add( program );
				rowEditor = new Editor( "/Admin/Programs/Program", $"{ProgramsPart.Title} › {program.Name}", program.Id );
				CompareProgram( program, row );
			}

			specialDays.AddRange(
				from program in programs
				from schedule in program.Schedules
				from row in schedule.Hours
				where row.Label is not null
				let times = row.Cells.SelectMany( c => c.Times ).Distinct().OrderBy( t => t.Start ).Select( ProgramText.Times )
				select $"{ProgramsPart.Title}: {program.Name}{( program.Schedules.Count > 1 ? $" › {schedule.Name}" : "" )} › {row.Label}, {HoursRow.NameOf( row.Days )} {string.Join( ", ", times )}"
			);
		}

		rowEditor = null;
		notMentioned.AddRange( programs.Where( p => !mentioned.Contains( p ) ).Select( p => $"{ProgramsPart.Title}: {p.Name}" ) );
	}

	private void CompareProgram( SiteProgram program, BrochureFile.Program row )
	{
		var slug = program.Slug;
		Money( ProgramsPart, slug, "price", $"{program.Name} · Price", program, program.PriceCents, row.Price, v => program.PriceCents = v );
		Money( ProgramsPart, slug, "publicPrice", $"{program.Name} · Public Price", program, program.PublicPriceCents, row.PublicPrice, v => program.PublicPriceCents = v );
		Text( ProgramsPart, slug, "priceUnit", $"{program.Name} · Per", program, program.PriceUnit, row.PriceUnit, v => program.PriceUnit = v, Exact );

		var mentioned = new HashSet<string>( StringComparer.OrdinalIgnoreCase );

		foreach ( var scheduleRow in row.Schedules ?? [] )
		{
			var schedule = Find( program.Schedules, s => s.Name, scheduleRow.Match );

			if ( schedule is null )
			{
				NoRow( ProgramsPart, $"a schedule of {program.Name}", $"{program.Name} › {scheduleRow.Match}", null );
				continue;
			}

			mentioned.Add( schedule.Name );
			var name = schedule.Name;
			var label = $"{program.Name} › {name}";

			if ( scheduleRow.Sessions is { Count: > 0 } sessionRows )
			{
				var sessions = ParseSessions( sessionRows, out var problem );

				if ( sessions is null )
				{
					Bad( ProgramsPart, $"{label} · Sessions", $"{sessionRows.Count} sessions", problem! );
				}
				else
				{
					sessions = [ .. sessions.Select( ( s, i ) => s.Notes is null && i < schedule.Sessions.Count ? s with { Notes = schedule.Sessions[ i ].Notes } : s ) ];
					Offer( ProgramsPart, slug, "sessions", $"{label} · Sessions", program, SessionDates( schedule.Sessions ) == SessionDates( sessions ),
						SessionsSummary( schedule.Sessions ), SessionsSummary( sessions ),
						() => program.Schedules = [ .. program.Schedules.Select( s => s.Name == name ? s with { Sessions = sessions } : s ) ],
						[ .. Enumerable.Range( 0, Math.Max( schedule.Sessions.Count, sessions.Count ) ).Select( i => new Pair(
							i < schedule.Sessions.Count ? SessionLine( schedule.Sessions[ i ] ) : null,
							i < sessions.Count ? SessionLine( sessions[ i ] ) : null
						) ) ],
						name,
						new Editor( "/Admin/Programs/Schedules", $"{ProgramsPart.Title} › {program.Name} › Schedules", program.Id )
					);
				}
			}

			if ( scheduleRow.Hours is { Count: > 0 } hoursRows )
			{
				var parsed = ParseHours( hoursRows, program.Levels, out var problem );
				var special = schedule.Hours.Where( r => r.Label is not null ).ToList();
				var weekly = schedule.Hours.Where( r => r.Label is null ).ToList();
				var hours = parsed is null ? null : WithoutSpecialDays( parsed, special, weekly );

				if ( hours is null )
				{
					Bad( ProgramsPart, $"{label} · Weekly Hours", $"{hoursRows.Count} rows", problem! );
				}
				else if ( hours.Count > 0 )
				{
					var now = Canonical( weekly, program.Levels );
					Offer( ProgramsPart, slug, "hours", $"{label} · Weekly Hours", program, HoursMeaning( now ).SequenceEqual( HoursMeaning( hours ) ),
						HoursSummary( now ), HoursSummary( hours ),
						() => program.Schedules = [ .. program.Schedules.Select( s => s.Name == name ? s with { Hours = [ .. hours, .. special ] } : s ) ],
						HoursPairs( HoursByDay( now, program.Levels ), HoursByDay( hours, program.Levels ) ),
						name,
						new Editor( "/Admin/Programs/Hours", $"{ProgramsPart.Title} › {program.Name} › Weekly Hours", program.Id )
					);
				}
			}
		}

		notMentioned.AddRange( program.Schedules.Where( s => !mentioned.Contains( s.Name ) ).Select( s => $"{ProgramsPart.Title}: {program.Name} › {s.Name}" ) );
	}

	private void AddAiUnmatched( IReadOnlyList<BrochureFile.UnmatchedRow>? rows )
	{
		foreach ( var row in rows ?? [] )
		{
			if ( string.IsNullOrWhiteSpace( row.Label ) && string.IsNullOrWhiteSpace( row.Details ) ) continue;

			unmatched.Add( new( PartOf( row.Section )?.Title ?? row.Section?.Trim() ?? "Other", row.Label?.Trim() ?? "", row.Details?.Trim(), row.Suggestion?.Trim() ) );
		}
	}

	/// <summary>Puts each unsure reason on the change to its row's named field (every change to the row when it names none), else in the notes.</summary>
	private void AttachReview( BrochureFile.ReviewPart? review )
	{
		foreach ( var unsure in review?.Unsure ?? [] )
		{
			if ( string.IsNullOrWhiteSpace( unsure.Reason ) ) continue;

			var part = PartOf( unsure.Section );
			var match = unsure.Match?.Trim() ?? "";
			var rowChanges = changes
				.Select( ( c, i ) => ( Change: c, Index: i ) )
				.Where( x => ( part is null || x.Change.Section == part.Title ) && RowMatches( x.Change, match ) )
				.ToList();
			var targets = string.IsNullOrWhiteSpace( unsure.Field )
				? rowChanges
				: rowChanges.Where( x => string.Equals( x.Change.Field, unsure.Field.Trim(), StringComparison.OrdinalIgnoreCase ) ).ToList();

			if ( targets.Count == 0 )
			{
				notes.Add( $"{part?.Title ?? unsure.Section ?? "Other"}{( match.Length == 0 ? "" : $" · {match}" )}: {unsure.Reason.Trim()}" );
				continue;
			}

			foreach ( var ( change, index ) in targets )
			{
				changes[ index ] = change with { Unsure = [ .. change.Unsure, unsure.Reason.Trim() ] };
			}
		}

		notes.AddRange( ( review?.Notes ?? [] ).Where( n => !string.IsNullOrWhiteSpace( n ) ).Select( n => n.Trim() ) );
	}

	private static bool RowMatches( Change change, string match ) =>
		string.Equals( change.RowKey, match, StringComparison.OrdinalIgnoreCase )
		|| change.RowKey.Length == 0 && string.Equals( change.Field, match, StringComparison.OrdinalIgnoreCase );

	private static Part? PartOf( string? section ) =>
		Parts.FirstOrDefault( p => string.Equals( p.Title, section?.Trim(), StringComparison.OrdinalIgnoreCase ) || string.Equals( p.FileName, section?.Trim(), StringComparison.OrdinalIgnoreCase ) );

	private static T? Find<T>( IEnumerable<T> rows, Func<T, string> name, string? match ) where T : class =>
		string.IsNullOrWhiteSpace( match ) ? null : rows.FirstOrDefault( r => string.Equals( name( r ).Trim(), match.Trim(), StringComparison.OrdinalIgnoreCase ) );

	/// <param name="extra">The schedule's name, for a schedule's changes; keeps their ids apart.</param>
	private void Offer( Part part, string rowKey, string field, string label, object row, bool same, string now, string @new, Action apply, IReadOnlyList<Pair>? details = null, string? extra = null, Editor? correctIn = null )
	{
		if ( same )
		{
			Same++;
			return;
		}

		var id = string.Join( "|", new[] { part.Key, rowKey, extra, field }.Where( p => p is not null ) );
		changes.Add( new Change( id, part.Title, label, now, @new, [], details ) { Row = row, RowKey = rowKey, Field = field, Apply = apply, CorrectIn = correctIn ?? rowEditor ?? new Editor( part.Page, part.Title ) } );
	}

	private void NoRow( Part part, string what, string? name, string? details ) =>
		unmatched.Add( new( part.Title, name?.Trim() ?? "", details, $"The AI matched it to {what} named “{name?.Trim()}”, which the {SiteName} draft doesn't have. Add it, or fix its name and process the results again." ) );

	private void Bad( Part part, string label, string? value, string problem ) =>
		unmatched.Add( new( part.Title, label, value, $"Not imported: {problem}" ) );

	private void Money( Part part, string rowKey, string field, string label, object row, int? now, decimal? brochure, Action<int?> set )
	{
		if ( brochure is not { } dollars ) return;

		var cents = (int)Math.Round( dollars * 100, MidpointRounding.AwayFromZero );

		if ( cents < 0 || cents > MaxCents )
		{
			Bad( part, label, Show( dollars ), "amounts run from $0 to $10,000." );
			return;
		}

		Offer( part, rowKey, field, label, row, now == cents, Cents( now ), Cents( cents ), () => set( cents ) );
	}

	private void Percent( Part part, string rowKey, string field, string label, object row, decimal? now, decimal? brochure, Action<decimal?> set )
	{
		if ( brochure is not { } percent ) return;

		if ( percent < 0 || percent > 100 )
		{
			Bad( part, label, $"{percent}%", "a percent runs from 0 to 100." );
			return;
		}

		Offer( part, rowKey, field, label, row, now == percent, now is null ? "Blank" : $"{now:0.##}%", $"{percent:0.##}%", () => set( percent ) );
	}

	private void Date( Part part, string rowKey, string field, string label, object row, DateOnly? now, string? brochure, Action<DateOnly?> set )
	{
		if ( string.IsNullOrWhiteSpace( brochure ) ) return;

		if ( !TryDate( brochure, out var date ) )
		{
			Bad( part, label, brochure, "dates are written YYYY-MM-DD." );
			return;
		}

		Offer( part, rowKey, field, label, row, now == date, ShowDate( now ), ShowDate( date ), () => set( date ) );
	}

	/// <param name="compare">Reduces both values before comparing, so formatting alone isn't a change.</param>
	private void Text( Part part, string rowKey, string field, string label, object row, string? now, string? brochure, Action<string?> set, Func<string, string> compare )
	{
		if ( string.IsNullOrWhiteSpace( brochure ) ) return;

		var value = brochure.Trim();
		Offer( part, rowKey, field, label, row, now is not null && compare( now.Trim() ) == compare( value ), string.IsNullOrWhiteSpace( now ) ? "Blank" : now, value, () => set( value ) );
	}

	private static string Exact( string text ) => text;

	private static string Digits( string text ) => new( [ .. text.Where( char.IsDigit ) ] );

	private static string LettersAndDigits( string text ) => new( [ .. text.Where( char.IsLetterOrDigit ).Select( char.ToUpperInvariant ) ] );

	private static List<RateWindow>? ParseWindows( IReadOnlyList<BrochureFile.RateTime> times, out string? problem )
	{
		var windows = new List<RateWindow>();
		problem = null;

		foreach ( var time in times )
		{
			var days = ParseDays( time.Days );

			if ( days is null || days.Count == 0 )
			{
				problem = "each time needs days named in full (Monday).";
				return null;
			}

			if ( !TryTime( time.From, out var from ) || !TryTime( time.Until, out var until ) || until <= from )
			{
				problem = "each time needs a from and until written HH:mm, until after from.";
				return null;
			}

			var flags = days.Aggregate( RateDays.None, ( all, d ) => all | (RateDays)( 1 << ( ( (int)d + 6 ) % 7 ) ) );
			windows.Add( new RateWindow( flags, from, until ) );
		}

		return windows;
	}

	private static List<ProgramSession>? ParseSessions( IReadOnlyList<BrochureFile.Session> rows, out string? problem )
	{
		var sessions = new List<ProgramSession>();
		problem = null;

		foreach ( var row in rows )
		{
			var name = row.Name?.Trim();
			var ranges = ParseRanges( row.Ranges, oneDay: false );
			var skips = ParseRanges( row.Skips, oneDay: true );

			if ( string.IsNullOrEmpty( name ) || ranges is not { Count: > 0 } || skips is null )
			{
				problem = $"session “{name}” needs a name and dates written YYYY-MM-DD, each range two days or more.";
				return null;
			}

			sessions.Add( new ProgramSession { Name = name, Ranges = ranges, Skips = skips, Notes = string.IsNullOrWhiteSpace( row.Notes ) ? null : row.Notes.Trim() } );
		}

		return sessions;
	}

	private static List<DateRange>? ParseRanges( IReadOnlyList<BrochureFile.Dates>? rows, bool oneDay )
	{
		var ranges = new List<DateRange>();

		foreach ( var row in rows ?? [] )
		{
			if ( !TryDate( row.First, out var first ) ) return null;

			var last = first;
			if ( !string.IsNullOrWhiteSpace( row.Last ) && !TryDate( row.Last, out last ) ) return null;
			if ( oneDay ? last < first : last <= first ) return null;

			ranges.Add( new DateRange { First = first, Last = last } );
		}

		return [ .. ranges.OrderBy( r => r.First ) ];
	}

	private static List<HoursRow>? ParseHours( IReadOnlyList<BrochureFile.Hours> rows, IReadOnlyList<ProgramLevel> levels, out string? problem )
	{
		var hours = new List<HoursRow>();
		problem = null;

		foreach ( var row in rows )
		{
			var days = ParseDays( row.Days );

			if ( days is null || days.Count == 0 )
			{
				problem = "each row needs days named in full (Monday).";
				return null;
			}

			var cells = new List<HoursCell>();

			foreach ( var cell in row.Cells ?? [] )
			{
				var level = levels.FirstOrDefault( l => string.Equals( l.Key, cell.Level?.Trim(), StringComparison.OrdinalIgnoreCase ) );

				if ( level is null )
				{
					problem = $"the level “{cell.Level}” isn't one of the program's levels ({string.Join( ", ", levels.Select( l => l.Key ) )}).";
					return null;
				}

				var times = new List<TimeRange>();

				foreach ( var time in cell.Times ?? [] )
				{
					if ( !TryTime( time.Start, out var start ) || !TryTime( time.End, out var end ) || end <= start )
					{
						problem = $"{level.Name}'s times need a start and end written HH:mm, end after start.";
						return null;
					}

					times.Add( new TimeRange { Start = start, End = end } );
				}

				cells.Add( new HoursCell { LevelKey = level.Key, Times = times } );
			}

			hours.Add( new HoursRow { Days = days, Cells = cells } );
		}

		return Canonical( hours, levels );
	}

	/// <returns>The rows with each one's days Monday first, its cells in level order and its times in order, leaving out cells with no times.</returns>
	private static List<HoursRow> Canonical( IEnumerable<HoursRow> rows, IReadOnlyList<ProgramLevel> levels ) =>
	[
		.. rows.Select( r => new HoursRow
		{
			Days = [ .. r.Days.Distinct().OrderBy( d => ( (int)d + 6 ) % 7 ) ],
			Cells =
			[
				.. r.Cells
					.Where( c => c.Times.Count > 0 )
					.OrderBy( c => levels.Select( l => l.Key ).ToList().IndexOf( c.LevelKey ) )
					.Select( c => c with { Times = [ .. c.Times.OrderBy( t => t.Start ).ThenBy( t => t.End ) ] } )
			]
		} )
	];

	private static List<DayOfWeek>? ParseDays( IReadOnlyList<string>? names )
	{
		var days = new List<DayOfWeek>();

		foreach ( var name in names ?? [] )
		{
			if ( !Enum.TryParse<DayOfWeek>( name?.Trim(), true, out var day ) || !Enum.IsDefined( day ) || int.TryParse( name, out _ ) ) return null;

			days.Add( day );
		}

		return [ .. days.Distinct().OrderBy( d => ( (int)d + 6 ) % 7 ) ];
	}

	private static bool TryDate( string? text, out DateOnly date ) =>
		DateOnly.TryParseExact( text?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date );

	private static bool TryTime( string? text, out TimeOnly time ) =>
		TimeOnly.TryParseExact( text?.Trim(), [ "HH:mm", "H:mm" ], CultureInfo.InvariantCulture, DateTimeStyles.None, out time );

	private static bool SameJson<T>( T now, T brochure ) => JsonSerializer.Serialize( now ) == JsonSerializer.Serialize( brochure );

	/// <returns>Each session's dates and skips in order; names and notes the brochure rarely states aren't compared.</returns>
	private static string SessionDates( IEnumerable<ProgramSession> sessions ) =>
		JsonSerializer.Serialize( sessions.Select( s => new { Ranges = s.Ranges.OrderBy( r => r.First ), Skips = s.Skips.OrderBy( r => r.First ) } ) );

	/// <returns>The brochure's rows without the times that only a special day has, which would otherwise be added again as weekly classes.</returns>
	private static List<HoursRow> WithoutSpecialDays( IReadOnlyList<HoursRow> brochure, IReadOnlyList<HoursRow> special, IReadOnlyList<HoursRow> weekly )
	{
		var only = HoursMeaning( special ).Except( HoursMeaning( weekly ) ).ToHashSet();

		return
		[
			.. brochure
				.SelectMany( row => !HoursMeaning( [ row ] ).Any( only.Contains ) ? [ row ] : row.Days.Select( day => new HoursRow
				{
					Days = [ day ],
					Cells =
					[
						.. row.Cells
							.Select( c => c with { Times = [ .. c.Times.Where( t => !only.Contains( Meaning( day, c.LevelKey, t ) ) ) ] } )
							.Where( c => c.Times.Count > 0 )
					]
				} ) )
				.Where( row => row.Cells.Count > 0 )
		];
	}

	/// <returns>Every day, level and time the rows give, so rows joining or splitting the same days compare equal.</returns>
	private static IEnumerable<string> HoursMeaning( IEnumerable<HoursRow> rows ) => rows
		.SelectMany( r => r.Days.SelectMany( d => r.Cells.SelectMany( c => c.Times.Select( t => Meaning( d, c.LevelKey, t ) ) ) ) )
		.Distinct()
		.Order( StringComparer.Ordinal );

	private static string Meaning( DayOfWeek day, string levelKey, TimeRange time ) =>
		$"{( (int)day + 6 ) % 7}|{levelKey}|{time.Start.ToString( "HH:mm", CultureInfo.InvariantCulture )}|{time.End.ToString( "HH:mm", CultureInfo.InvariantCulture )}";

	private static string Cents( int? cents ) => cents is not { } c ? "Blank" : c % 100 == 0 ? $"${c / 100}" : $"${c / 100m:0.00}";

	private static string Show( decimal? dollars ) => dollars is not { } d ? "" : d == decimal.Truncate( d ) ? $"${d:0}" : $"${d:0.00}";

	private static string ShowDate( DateOnly? date ) => date?.ToString( "MMM d, yyyy", CultureInfo.InvariantCulture ) ?? "Blank";

	private static string Windows( IReadOnlyList<RateWindow> windows ) => windows.Count == 0 ? "None" : string.Join( "; ", windows );

	private static string SessionsSummary( IReadOnlyList<ProgramSession> sessions )
	{
		var dates = sessions.SelectMany( s => s.Ranges ).ToList();
		if ( dates.Count == 0 ) return sessions.Count == 0 ? "None" : $"{sessions.Count} sessions";

		var span = ProgramText.Dates( new DateRange { First = dates.Min( d => d.First ), Last = dates.Max( d => d.Last ) } );
		return $"{sessions.Count} session{( sessions.Count == 1 ? "" : "s" )}, {span}";
	}

	private static string SessionLine( ProgramSession session ) =>
		$"{session.Name}: {string.Join( ", ", session.Ranges.Select( ProgramText.Dates ) )}"
		+ ( session.Skips.Count == 0 ? "" : $"; skips {string.Join( ", ", session.Skips.Select( ProgramText.Dates ) )}" )
		+ ( session.Notes is null ? "" : $"; notes: {Whitespace().Replace( session.Notes, " " )}" );

	/// <returns>e.g. "35 class times, Mon-Sat".</returns>
	private static string HoursSummary( IReadOnlyList<HoursRow> rows )
	{
		var count = HoursMeaning( rows ).Count();
		var days = rows.SelectMany( r => r.Days ).Distinct().ToList();
		return count == 0 ? "None" : $"{count} class time{( count == 1 ? "" : "s" )}, {HoursRow.NameOf( days )}";
	}

	/// <returns>Each day either side has, Monday first.</returns>
	private static List<Pair> HoursPairs( Dictionary<DayOfWeek, string> before, Dictionary<DayOfWeek, string> after ) =>
	[
		.. before.Keys.Union( after.Keys )
			.OrderBy( d => ( (int)d + 6 ) % 7 )
			.Select( d => new Pair( before.GetValueOrDefault( d ), after.GetValueOrDefault( d ) ) )
	];

	/// <returns>Each day with times, and that day's line: "Tuesday: Beginners 4:00-5:00 PM; Advanced 6:00-7:00 PM".</returns>
	private static Dictionary<DayOfWeek, string> HoursByDay( IReadOnlyList<HoursRow> rows, IReadOnlyList<ProgramLevel> levels ) =>
		rows
			.SelectMany( r => r.Days.Select( d => ( Day: d, r.Cells ) ) )
			.GroupBy( x => x.Day )
			.Select( g =>
			{
				var cells = levels
					.Select( l => ( Level: l, Times: g.SelectMany( x => x.Cells ).Where( c => c.LevelKey == l.Key ).SelectMany( c => c.Times ).Distinct().OrderBy( t => t.Start ).ToList() ) )
					.Where( c => c.Times.Count > 0 )
					.Select( c => $"{c.Level.Name} {string.Join( ", ", c.Times.Select( ProgramText.Times ) )}" )
					.ToList();
				return ( Day: g.Key, Text: cells.Count == 0 ? null : $"{g.Key}: {string.Join( "; ", cells )}" );
			} )
			.Where( x => x.Text is not null )
			.ToDictionary( x => x.Day, x => x.Text! );

	[GeneratedRegex( @"\s+" )]
	private static partial Regex Whitespace();
}
