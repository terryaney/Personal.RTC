using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Rtc.Web.Configuration;
using Rtc.Web.Data;
using Rtc.Web.Infrastructure;
using Rtc.Web.Pages.Admin;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Admin.Members;
using Rtc.Web.Pages.Admin.Reports;
using Rtc.Web.Pages.Courts;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo( "en-US" );
var preview = args.Contains( "--preview" );
var root = Path.GetFullPath( Path.Combine( AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src" ) );
var data = Path.Combine( Path.GetTempPath(), "Rtc.VerifyMembers-" + Guid.NewGuid().ToString( "N" ) );
Directory.CreateDirectory( data );
var builder = WebApplication.CreateBuilder( new WebApplicationOptions { ContentRootPath = root } );
builder.WebHost.UseUrls( preview ? "http://127.0.0.1:5065" : "http://127.0.0.1:0" );
builder.Logging.SetMinimumLevel( LogLevel.Warning );
builder.Configuration.AddInMemoryCollection( new Dictionary<string, string?> { ["Rtc:DataPath"] = data, ["Logging:LogLevel:Default"] = "Warning", ["Logging:LogLevel:Microsoft.EntityFrameworkCore"] = "Warning" } );
builder.Services.AddRtcData( builder.Configuration );
builder.Services.AddRtcSignIn( builder.Configuration );
builder.Services.AddSingleton<TimeProvider>( new FixedTime() );
builder.Services.AddSingleton<IEmailSender, NoEmail>();
builder.Services.AddAuthentication( "Verification" ).AddScheme<AuthenticationSchemeOptions, VerificationAuth>( "Verification", _ => { } );
builder.Services.Configure<RouteOptions>( options =>
{
	options.SetParameterPolicy<AdminSite.RouteConstraint>( AdminSite.ConstraintName );
	options.SetParameterPolicy<AdminSite.ClubConstraint>( AdminSite.ClubConstraintName );
	options.SetParameterPolicy<AdminSite.AreaConstraint>( AdminSite.AreaConstraintName );
} );
builder.Services.AddRazorPages( options =>
{
	options.Conventions.AuthorizeFolder( "/Admin", StaffPolicies.AdminPages );
	options.Conventions.AddFolderApplicationModelConvention( "/Admin", model => model.Filters.Add( new RuleMessagesFilter() ) );
} ).AddApplicationPart( typeof( MemberModel ).Assembly );

await using var app = builder.Build();
app.UsePathBase( "/rtc" );
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.MapRazorPages();

try
{
	using ( var scope = app.Services.CreateScope() )
	{
		var db = scope.ServiceProvider.GetRequiredService<RtcDbContext>();
		await db.Database.EnsureCreatedAsync();
		await SeedAsync( db );
		await MembershipSchemaChecksAsync( db );
		await QueryChecksAsync( db );
		await ClosureChecksAsync( db );
		await BookingChecksAsync( db );
		await BookingAuditChecksAsync( db );
	}
	await DraftChecksAsync( app.Services );

	await app.StartAsync();
	var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
	Console.WriteLine( $"Verification server: {address}" );
	if ( preview )
	{
		Console.WriteLine( $"Verification data: {data}" );
		await app.WaitForShutdownAsync();
	}
	else
	{
		await HttpChecksAsync( address, app.Services );
		await SimpleMembershipChecksAsync( address, app.Services );
		using var scope = app.Services.CreateScope();
		await TypedGuestChecksAsync( scope.ServiceProvider.GetRequiredService<RtcDbContext>() );
		await DropInChecksAsync( scope.ServiceProvider.GetRequiredService<RtcDbContext>() );
		await DropInListingChecksAsync( address, scope.ServiceProvider.GetRequiredService<RtcDbContext>() );
		await BookingCsvFeeChecksAsync( address, scope.ServiceProvider.GetRequiredService<RtcDbContext>() );
		await AutoScheduleChecksAsync( address, scope.ServiceProvider.GetRequiredService<RtcDbContext>() );
		Console.WriteLine( "PASS: member management, guest audit, authorization, paging, CSV, and household checks." );
	}
}
finally
{
	await app.StopAsync();
	await app.DisposeAsync();
	Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
	Directory.Delete( data, recursive: true );
}

static void Check( bool condition, string message )
{
	if ( !condition ) throw new InvalidOperationException( message );
}

static async Task AutoScheduleChecksAsync( string address, RtcDbContext db )
{
	var site = await db.Sites.SingleAsync( s => s.Code == "indoor" );
	var first = new DateOnly( 2026, 12, 3 );
	var blocked = first.AddDays( 7 );
	var laterBlock = first.AddDays( 14 );
	var excluded = first.AddDays( 21 );
	var now = new DateTime( 2026, 12, 1, 12, 0, 0 );
	var court = new Court { Site = site, Number = 900, Name = "Court 900", Active = true };
	var otherCourt = new Court { Site = site, Number = 901, Name = "Court 901", Active = true };
	var importCourt = new Court { Site = site, Number = 902, Name = "Court 902", Active = true };
	var quickstartCourt = new Court { Site = site, Number = 903, Name = "Court 903", Active = true };
	var hours = new HoursRow { Days = [ DayOfWeek.Thursday ], Cells = [ new HoursCell { LevelKey = "L1", Times = [ new() { Start = new( 9, 30 ), End = new( 11, 0 ) } ] } ] };
	var schedule = new ProgramSchedule { Key = "S2", Name = "Thursdays", Hours = [ hours ], Sessions = [ new ProgramSession
	{
		Name = "December", Ranges = [ new() { First = first, Last = excluded } ], Skips = [ new() { First = excluded, Last = excluded } ]
	} ] };
	var program = new SiteProgram { Site = site, Slug = "auto-schedule-demo", Name = "Auto Schedule Demo", Active = true, RecordDropInNames = true,
		PriceCents = 1800, PublicPriceCents = 2800, PriceUnit = "Visit", Levels = [ new() { Key = "L1", Name = "Open" } ],
		Schedules = [ schedule, schedule with { Key = "S3", Name = "Drop-in dates", Sessions = [] } ] };
	var defaultProgram = new SiteProgram { Site = site, Slug = "auto-schedule-default", Name = "Default Demo", Active = true, Levels = program.Levels,
		Schedules = [ schedule with { Name = "Default Schedule", Sessions = [], Hours = [ hours, hours with
			{ Cells = [ new HoursCell { LevelKey = "L1", Times = [ new() { Start = new( 10, 0 ), End = new( 11, 0 ) } ] } ] } ] } ] };
	var openSeason = new SiteProgram { Site = site, Slug = "auto-schedule-open-season", Name = "Open Season Demo", Active = true, Levels = program.Levels,
		Schedules = [ schedule with { Name = "Default Schedule", Sessions = [], Hours = [ hours with
		{
			Days = [ DayOfWeek.Tuesday ], Cells = [ new() { LevelKey = "L1", Times = [ new() { Start = new( 17, 30 ), End = new( 19, 0 ) } ] } ]
		} ] } ] };
	SiteProgram SeasonProgram( string slug, string name, int hour ) => new()
	{
		Site = site, Slug = slug, Name = name, Active = true, Levels = program.Levels,
		Schedules = [ openSeason.Schedules[ 0 ] with { Hours = [ hours with
		{
			Days = [ DayOfWeek.Tuesday ], Cells = [ new() { LevelKey = "L1", Times = [ new() { Start = new( hour, 0 ), End = new( hour + 1, 0 ) } ] } ]
		} ] } ]
	};
	var changedCourts = SeasonProgram( "auto-schedule-court-change", "Changed Courts Demo", 19 );
	var ambiguous = SeasonProgram( "auto-schedule-ambiguous", "Ambiguous Demo", 20 );
	var juniors = new SiteProgram { Site = site, Slug = "auto-schedule-juniors", Name = "Junior Demo", Active = true,
		Levels = [ new() { Key = "L1", Name = "Beginner" }, new() { Key = "L2", Name = "Advanced" }, new() { Key = "L3", Name = "Unused" } ],
		Schedules = [ schedule with { Name = "Default Schedule", Hours = [ hours with
		{
			Cells = [ hours.Cells[ 0 ], new() { LevelKey = "L2", Times = [ new() { Start = new( 11, 0 ), End = new( 12, 0 ) } ] } ]
		} ] } ] };
	var quickstart = new SiteProgram { Site = site, Slug = "auto-schedule-quickstart", Name = "Quickstart Demo", Active = true,
		Levels = [ new() { Key = "L1", Name = "Quickstart I" }, new() { Key = "L2", Name = "Quickstart II" } ],
		Schedules = [ schedule with { Name = "Default Schedule", Hours = [ hours with
		{
			Cells = [ new() { LevelKey = "L1", Times = [ new() { Start = new( 9, 0 ), End = new( 9, 45 ) } ] },
				new() { LevelKey = "L2", Times = [ new() { Start = new( 9, 45 ), End = new( 10, 30 ) } ] } ]
		} ] } ] };
	var gapped = new SiteProgram { Site = site, Slug = "auto-schedule-gapped", Name = "Gapped Demo", Active = true, Levels = quickstart.Levels,
		Schedules = [ schedule with { Name = "Default Schedule", Hours = [ hours with
		{
			Cells = [ new() { LevelKey = "L1", Times = [ new() { Start = new( 12, 0 ), End = new( 12, 45 ) } ] },
				new() { LevelKey = "L2", Times = [ new() { Start = new( 13, 0 ), End = new( 13, 45 ) } ] } ]
		} ] } ] };
	Booking Hold( DateOnly date, Court? onCourt = null, TimeOnly? start = null, TimeOnly? end = null )
	{
		var booking = new Booking { Site = site, Date = date, Start = start ?? new( 9, 30 ), End = end ?? new( 11, 0 ), Type = BookingType.PrivateLesson, CreatedBy = "verify", CreatedAt = now };
		var segment = new BookingSegment { Booking = booking, Court = onCourt ?? court, Start = booking.Start, End = booking.End };
		segment.FillSlots( date );
		booking.Segments.Add( segment );
		return booking;
	}
	var hold = Hold( blocked );
	var imported = Hold( first, importCourt );
	imported.Type = BookingType.Program;
	imported.SiteProgram = juniors;
	imported.ProgramName = juniors.Name;
	imported.ProgramScheduleKey = schedule.Key;
	imported.ProgramLevelKey = "L1";
	imported.Series = new BookingSeries { Site = site, SiteProgram = juniors, ProgramName = juniors.Name, ProgramScheduleKey = schedule.Key,
		ProgramLevelKey = "L1", ProgramLevel = "Beginner", Type = BookingType.Program, Weekdays = RateDays.Thursday, FirstDate = first, LastDate = first,
		Start = imported.Start, End = imported.End, CreatedAt = now, CreatedBy = "import" };
	var importedPair = Hold( first, quickstartCourt, new( 9, 0 ), new( 10, 30 ) );
	importedPair.Type = BookingType.Program;
	importedPair.SiteProgram = quickstart;
	importedPair.ProgramName = quickstart.Name;
	importedPair.ProgramLevelKey = "L1";
	importedPair.ProgramScheduleKey = schedule.Key;
	importedPair.CourtDisplay = "QS1 9:00-9:45, QS2 9:45-10:30";
	var quickstartHold = Hold( blocked, quickstartCourt );
	var tuesday = DateOnly.FromDateTime( now );
	Booking SeedSeries( SiteProgram owner, DateOnly date, int hour, int minute, TimeOnly end )
	{
		var booking = Hold( date, quickstartCourt, new( hour, minute ), end );
		booking.Type = BookingType.Program;
		booking.SiteProgram = owner;
		booking.ProgramName = owner.Name;
		booking.Series = new BookingSeries { Site = site, SiteProgram = owner, ProgramName = owner.Name, Type = BookingType.Program,
			Weekdays = RateDays.Tuesday, FirstDate = date, LastDate = date, Start = booking.Start, End = end, CreatedAt = now, CreatedBy = "import" };
		return booking;
	}
	var openSeed = SeedSeries( openSeason, tuesday, 17, 30, new( 19, 0 ) );
	var exception = Hold( tuesday.AddDays( 7 ), court, new( 18, 0 ), new( 19, 30 ) );
	exception.Series = openSeed.Series;
	openSeed.Series!.LastDate = exception.Date;
	var changedSeed = SeedSeries( changedCourts, tuesday, 19, 0, new( 20, 0 ) );
	var firstAmbiguous = SeedSeries( ambiguous, tuesday, 20, 0, new( 21, 0 ) );
	var secondAmbiguous = SeedSeries( ambiguous, tuesday.AddDays( 7 ), 20, 0, new( 21, 0 ) );
	db.AddRange( program, defaultProgram, juniors, quickstart, gapped, otherCourt, hold, imported, importedPair, quickstartHold,
		openSeed, exception, changedSeed, firstAmbiguous, secondAmbiguous );
	await db.SaveChangesAsync();

	var bookingChoices = ( await BookingDialog.LoadAsync( db, site, first, now, true ) ).Programs.SelectMany( g => g.Items ).ToList();
	Check( bookingChoices.Where( c => c.ProgramId == juniors.Id && c.ScheduleKey == schedule.Key && c.Schedule is null ).Select( c => c.Level ).SequenceEqual( [ "Beginner", "Advanced" ] )
		&& bookingChoices.Count( c => c.ProgramId == juniors.Id ) == 2
		&& bookingChoices.Single( c => c.ProgramId == defaultProgram.Id ).Level is null,
		"The booking picker lists only scheduled levels for a multi-level program and the program name for a single level." );
	var parentClass = new BookingSave.Input( "2026-12-03", 570, 660, "Program", [ new( 570, [ otherCourt.Number ] ) ], [], false, null, juniors.Name,
		null, null, null, false, ProgramId: juniors.Id );
	var parentResult = await BookingSave.SaveAsync( db, new NoEmail(), site, parentClass, "verify", now, true );
	Check( parentResult.Problem?.Message == "Choose a level for this program.", "A new linked booking must choose a level for a multi-level program." );

	using var client = new HttpClient { BaseAddress = new Uri( address ) };
	const string path = "/admin/indoor/programs";
	static IEnumerable<(JsonElement Data, string Label, bool Disabled)> ScheduleChoices( string html ) =>
		Regex.Matches( html, "<button\\b[^>]*data-dialog-data=\"([^\"]+)\"[^>]*>([^<]+)</button>" ).Select( match =>
			( JsonSerializer.Deserialize<JsonElement>( WebUtility.HtmlDecode( match.Groups[ 1 ].Value ) ),
				WebUtility.HtmlDecode( match.Groups[ 2 ].Value ), Regex.IsMatch( match.Value, @"\sdisabled(?:=|\s|>)" ) ) );
	var index = await client.GetStringAsync( path );
	Check( index.Contains( "aria-controls=\"program-auto-court-list\"" ) && index.Contains( "aria-multiselectable=\"true\" data-auto-court-list" )
		&& index.Contains( $"aria-selected=\"false\" data-auto-court=\"{court.Number}\"" ) && index.Contains( $"aria-selected=\"false\" data-auto-court=\"{otherCourt.Number}\"" ),
		"Auto Schedule renders active courts as initially unselected options in the multi-select picker." );
	var choices = ScheduleChoices( index ).ToList();
	var juniorsRow = Regex.Match( index, """<tr [^>]*data-name="Junior Demo">.*?</tr>""", RegexOptions.Singleline ).Value;
	var singleLevelRow = Regex.Match( index, """<tr [^>]*data-name="Auto Schedule Demo">.*?</tr>""", RegexOptions.Singleline ).Value;
	Check( !juniorsRow.Contains( "role=\"separator\"" ) && !juniorsRow.Contains( "<h6 class=\"dropdown-header\">" )
		&& Regex.IsMatch( singleLevelRow, """<h6 class="dropdown-header">Thursdays</h6>\s*<button[^>]*>Dates</button>\s*<div class="dropdown-divider" role="separator"></div>\s*<h6 class="dropdown-header">Drop-in dates</h6>\s*<button[^>]*>Dates</button>""" ),
		"Schedule adds headings and a divider for multiple schedules and keeps the levels of one schedule together." );
	var quickstartRow = Regex.Match( index, """<tr [^>]*data-name="Quickstart Demo">.*?</tr>""", RegexOptions.Singleline ).Value;
	Check( ScheduleChoices( quickstartRow ).Select( c => ( c.Label, c.Disabled ) ).SequenceEqual( [ ( "Quickstart I + Quickstart II (Remaining)", false ) ] ),
		"Quickstart uses one scheduling choice for both levels and recognizes a previously booked block." );
	var gappedRow = Regex.Match( index, """<tr [^>]*data-name="Gapped Demo">.*?</tr>\s*<tr [^>]*data-row-follows[^>]*>.*?</tr>""", RegexOptions.Singleline ).Value;
	const string quarterWarning = "Contact support for more information.";
	Check( gappedRow.Contains( "<td colspan=\"4\">" ) && Regex.Matches( gappedRow, Regex.Escape( quarterWarning ) ).Count == 1
		&& ScheduleChoices( gappedRow ).Select( c => ( c.Label, c.Disabled ) ).SequenceEqual( [ ( "Quickstart I", true ), ( "Quickstart II", true ) ] ),
		"Unaligned classes with a gap have one full-width warning and remain disabled." );
	Check( index.Contains( "data-auto-schedule-modal" ) && !index.Contains( "Retry..." )
		&& choices.Where( c => c.Data.GetProperty( "programId" ).GetInt32() == program.Id ).Select( c => c.Data.GetProperty( "scheduleName" ).GetString() )
			.SequenceEqual( [ "Thursdays", "Drop-in dates" ] )
		&& choices.Single( c => c.Data.GetProperty( "programId" ).GetInt32() == defaultProgram.Id ).Label == "Default"
		&& choices.Where( c => c.Data.GetProperty( "programId" ).GetInt32() == juniors.Id ).Select( c => c.Label ).SequenceEqual( [ "Beginner (Remaining)", "Advanced" ] ),
		"Untouched dates use plain labels, and partly booked schedules without skips use Remaining." );
	async Task<string> AvailabilityAsync( int id, string level = "L1", string key = "S2", string range = "" ) =>
		await client.GetStringAsync( $"{path}?handler=ScheduleAvailability&programId={id}&scheduleKey={key}&levelKey={level}{range}" );
	var preview = await AvailabilityAsync( juniors.Id );
	Check( preview.Contains( "data-first-class=\"2026-12-10\"" ) && preview.Contains( "data-suggested-courts=\"902\"" ) && preview.Contains( "rtc-ctl" ),
		"Open Times starts on the first missing class and defaults to the court used by the imported booking." );
	var openRange = await AvailabilityAsync( program.Id, key: "S3", range: "&first=2026-12-04&last=2026-12-11" );
	Check( openRange.Contains( "data-first-class=\"2026-12-10\"" ), "Changing the range previews the first class within the new range." );
	var pairPreview = await AvailabilityAsync( quickstart.Id );
	Check( pairPreview.Contains( "data-first-class=\"2026-12-10\"" ) && pairPreview.Contains( "data-suggested-courts=\"903\"" )
		&& pairPreview.Contains( "9am-10:30am" ), "Quickstart previews the first missing full block on the originally booked court." );
	async Task<JsonElement> ScheduleAsync( string key = "S2", DateOnly? from = null, DateOnly? through = null, bool confirmed = false, int? programId = null,
		string level = "L1", int[]? selectedCourts = null )
	{
		var id = programId ?? program.Id;
		var html = await client.GetStringAsync( path );
		var token = Regex.Match( html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"" );
		using var request = new HttpRequestMessage( HttpMethod.Post, path + "?handler=AutoSchedule" )
		{
			Content = JsonContent.Create( new { programId = id, scheduleKey = key, levelKey = level, courts = selectedCourts ?? [ court.Number, otherCourt.Number ], first = from, last = through, confirmed } )
		};
		request.Headers.Add( "RequestVerificationToken", WebUtility.HtmlDecode( token.Groups[ 1 ].Value ) );
		using var response = await client.SendAsync( request );
		var body = await response.Content.ReadAsStringAsync();
		Check( response.IsSuccessStatusCode, $"Auto Schedule response: {response.StatusCode} {body}" );
		var result = JsonSerializer.Deserialize<JsonElement>( body );
		Check( result.GetProperty( "error" ).ValueKind == JsonValueKind.Null, $"Auto Schedule failed: {body}" );
		return result;
	}
	var initial = await ScheduleAsync( selectedCourts: [ otherCourt.Number, court.Number ] );
	var conflict = initial.GetProperty( "conflicts" ).EnumerateArray().Single();
	Check( initial.GetProperty( "booked" ).GetInt32() == 0 && initial.GetProperty( "requiresConfirmation" ).GetBoolean() && initial.GetProperty( "status" ).ValueKind == JsonValueKind.Null
		&& conflict.GetProperty( "date" ).GetString() == "2026-12-10" && conflict.GetProperty( "reason" ).GetString()!.Contains( "Court 900" ),
		"The conflict is shown before booking free dates, and the session skip is omitted." );
	Check( !await db.Bookings.AnyAsync( b => b.SiteProgramId == program.Id ) && !await db.BookingSeries.AnyAsync( s => s.SiteProgramId == program.Id ),
		"Reviewing conflicts leaves no bookings, series or retries behind." );
	var newHold = Hold( laterBlock );
	db.Bookings.Add( newHold );
	await db.SaveChangesAsync();
	var confirmed = await ScheduleAsync( confirmed: true );
	Check( confirmed.GetProperty( "booked" ).GetInt32() == 1 && !confirmed.GetProperty( "requiresConfirmation" ).GetBoolean() && confirmed.GetProperty( "status" ).GetString() == "PreviouslySkipped"
		&& confirmed.GetProperty( "statusLabel" ).GetString() == "Previously Skipped"
		&& confirmed.GetProperty( "conflicts" ).EnumerateArray().Select( c => c.GetProperty( "date" ).GetString() ).SequenceEqual( [ "2026-12-10", "2026-12-17" ] ),
		"Confirmation rechecks availability and reports a new conflict before committing the free date." );
	var retryChoice = ScheduleChoices( await client.GetStringAsync( path ) ).Single( c => c.Data.GetProperty( "programId" ).GetInt32() == program.Id
		&& c.Data.GetProperty( "scheduleKey" ).GetString() == schedule.Key );
	Check( retryChoice.Label == "Dates (Previously Skipped)" && !retryChoice.Disabled, "The schedule with recorded skipped dates remains available as Previously Skipped." );
	var run = await db.BookingSeries.AsNoTracking().SingleAsync( s => s.SiteProgramId == program.Id );
	Check( run.SkippedDates.SequenceEqual( [ blocked, laterBlock ] ), "Only the actual skipped dates are queued for retry." );
	await BookingSave.DeleteAsync( db, site, newHold.Id, BookingRepeat.Scope.One, "verify", now, true );
	var retryReview = await ScheduleAsync();
	Check( retryReview.GetProperty( "requiresConfirmation" ).GetBoolean() && !await db.Bookings.AnyAsync( b => b.SeriesId == run.Id && b.Date == laterBlock ),
		"Retry also waits for confirmation before booking part of the skipped dates." );
	var retryConfirmed = await ScheduleAsync( confirmed: true );
	Check( retryConfirmed.GetProperty( "booked" ).GetInt32() == 1 && retryConfirmed.GetProperty( "status" ).GetString() == "PreviouslySkipped",
		"A confirmed retry adds the cleared date and keeps the remaining conflict queued." );
	await BookingSave.DeleteAsync( db, site, hold.Id, BookingRepeat.Scope.One, "verify", now, true );
	var retry = await ScheduleAsync();
	var rows = await db.Bookings.AsNoTracking().Include( b => b.Segments ).Where( b => b.SiteProgramId == program.Id ).OrderBy( b => b.Date ).ToListAsync();
	Check( retry.GetProperty( "booked" ).GetInt32() == 1 && !retry.GetProperty( "requiresConfirmation" ).GetBoolean() && retry.GetProperty( "status" ).GetString() == "Complete"
		&& rows.Count == 3 && rows.All( b => b.SeriesId == run.Id && b.Segments.Count == 2 && b.ProgramScheduleKey == schedule.Key )
		&& rows.Any( b => b.Date == blocked ), "Retry adds the recovered date to the original series on the same courts." );
	Check( ScheduleChoices( await client.GetStringAsync( path ) ).Any( c => c.Data.GetProperty( "programId" ).GetInt32() == program.Id
		&& c.Data.GetProperty( "scheduleKey" ).GetString() == schedule.Key && c.Label == "Dates (Complete)" && c.Disabled ), "A fully booked choice is disabled." );
	Check( ( await ScheduleAsync() ).GetProperty( "booked" ).GetInt32() == 0, "Running the original schedule again cannot duplicate its dates." );
	var edit = new BookingSave.Input( "2026-12-03", 570, 660, "Program", [ new( 570, [ court.Number, otherCourt.Number ] ) ], [], false, null, program.Name,
		null, null, "Series update", true, BookingId: rows[ 0 ].Id, Scope: "following", ProgramId: program.Id, ScheduleKey: schedule.Key );
	var edited = await BookingSave.SaveAsync( db, new NoEmail(), site, edit, "verify", now, true );
	var updated = await db.Bookings.AsNoTracking().CountAsync( b => b.SeriesId == run.Id && b.Notes == "Series update" );
	Check( edited.Saved?.Following == 2 && updated == 3,
		$"Changing the series from its first date includes the retried date. Updated {updated}: {JsonSerializer.Serialize( edited )}" );
	var closure = new SiteException { Site = site, FirstDate = excluded, LastDate = excluded, Kind = SiteExceptionKind.Closed };
	db.SiteExceptions.Add( closure );
	await db.SaveChangesAsync();
	var allBlocked = await ScheduleAsync( "S3", excluded, excluded, confirmed: true );
	Check( allBlocked.GetProperty( "booked" ).GetInt32() == 0 && allBlocked.GetProperty( "status" ).GetString() == "PreviouslySkipped",
		"The date range for a drop-in can create a series even when all dates are blocked." );
	var pendingRun = await db.BookingSeries.AsNoTracking().SingleAsync( s => s.SiteProgramId == program.Id && s.ProgramScheduleKey == "S3" );
	db.SiteExceptions.Remove( closure );
	await db.SaveChangesAsync();
	var recovered = await ScheduleAsync( "S3", excluded, excluded, selectedCourts: [ otherCourt.Number ] );
	Check( recovered.GetProperty( "booked" ).GetInt32() == 1 && recovered.GetProperty( "status" ).GetString() == "Remaining"
		&& recovered.GetProperty( "statusLabel" ).GetString() == "Remaining"
		&& await db.Bookings.AnyAsync( b => b.SiteProgramId == program.Id && b.SeriesId != pendingRun.Id && b.Date == excluded
			&& b.Segments.Count == 1 && b.Segments.Any( s => s.Court.Number == otherCourt.Number ) )
		&& ( await db.BookingSeries.AsNoTracking().SingleAsync( s => s.Id == pendingRun.Id ) ).SkippedDates.Count == 0,
		"Recovering a skipped date clears its label, while completing a custom subset leaves the remaining default dates available." );
	var completeRange = await AvailabilityAsync( program.Id, key: "S3", range: "&first=2026-12-24&last=2026-12-24" );
	Check( !completeRange.Contains( "Change From or Through" ) && !completeRange.Contains( "data-first-class=\"2026-12-24\"" ),
		"A fully booked custom range has no court picker date or suggestion to change the dates." );
	var advanced = await ScheduleAsync( programId: juniors.Id, level: "L2", selectedCourts: [ otherCourt.Number ] );
	Check( advanced.GetProperty( "booked" ).GetInt32() == 3 && await db.Bookings.CountAsync( b => b.SiteProgramId == juniors.Id && b.ProgramLevelKey == "L2" ) == 3
		&& await db.Bookings.CountAsync( b => b.SiteProgramId == juniors.Id && b.ProgramLevelKey == "L1" ) == 1, "Scheduling a level only books that level's dates." );
	var beginner = await ScheduleAsync( programId: juniors.Id, selectedCourts: [ court.Number ] );
	Check( beginner.GetProperty( "requiresConfirmation" ).GetBoolean(), "A missing level also checks every date for conflicts." );
	var finished = await ScheduleAsync( programId: juniors.Id, selectedCourts: [ importCourt.Number ] );
	var finishedIndex = await client.GetStringAsync( path );
	Check( finished.GetProperty( "booked" ).GetInt32() == 2 && finishedIndex.Contains( "<span data-submenu-label>Schedule (Complete)</span>" )
		&& ScheduleChoices( finishedIndex ).Where( c => c.Data.GetProperty( "programId" ).GetInt32() == juniors.Id ).All( c => c.Disabled )
		&& await db.Bookings.CountAsync( b => b.SiteProgramId == juniors.Id && b.ProgramLevelKey == "L1" && b.SeriesId == imported.SeriesId ) == 3
		&& !await db.Bookings.AnyAsync( b => b.SeriesId == imported.SeriesId && b.Date == excluded ),
		"Completing both levels disables Schedule and extends the imported series without adding the session skip." );
	var overlapDate = excluded.AddDays( 7 );
	var overlap = await ScheduleAsync( from: overlapDate, through: overlapDate, programId: defaultProgram.Id );
	Check( overlap.GetProperty( "requiresConfirmation" ).GetBoolean() && overlap.GetProperty( "conflicts" ).EnumerateArray().Single().GetProperty( "reason" ).GetString()!.Contains( "in this run" )
		&& !await db.Bookings.AnyAsync( b => b.SiteProgramId == defaultProgram.Id ), "Two class times in the same run cannot both hold the same court slot, even in the preview." );
	var overlapConfirmed = await ScheduleAsync( from: overlapDate, through: overlapDate, confirmed: true, programId: defaultProgram.Id );
	Check( overlapConfirmed.GetProperty( "booked" ).GetInt32() == 1 && overlapConfirmed.GetProperty( "status" ).GetString() == "PreviouslySkipped",
		"Confirming overlapping class times books the first and queues the other." );

	var pair = await ScheduleAsync( programId: quickstart.Id, selectedCourts: [ quickstartCourt.Number ] );
	Check( pair.GetProperty( "requiresConfirmation" ).GetBoolean() && pair.GetProperty( "conflicts" ).GetArrayLength() == 1
		&& await db.Bookings.CountAsync( b => b.SiteProgramId == quickstart.Id ) == 1, "A conflict blocks the full Quickstart pair until confirmation." );
	var confirmedPair = await ScheduleAsync( programId: quickstart.Id, selectedCourts: [ quickstartCourt.Number ], confirmed: true );
	Check( confirmedPair.GetProperty( "booked" ).GetInt32() == 1 && confirmedPair.GetProperty( "status" ).GetString() == "PreviouslySkipped", "Only the free Quickstart pair is booked." );
	await BookingSave.DeleteAsync( db, site, quickstartHold.Id, BookingRepeat.Scope.One, "verify", now, true );
	var completedPair = await ScheduleAsync( programId: quickstart.Id, selectedCourts: [ quickstartCourt.Number ] );
	var pairedBookings = await db.Bookings.AsNoTracking().Include( b => b.Series ).Include( b => b.Segments ).Where( b => b.SiteProgramId == quickstart.Id && b.Id != importedPair.Id ).ToListAsync();
	Check( completedPair.GetProperty( "booked" ).GetInt32() == 1 && completedPair.GetProperty( "status" ).GetString() == "Complete"
		&& pairedBookings.Count == 2 && pairedBookings.Select( b => b.SeriesId ).Distinct().Count() == 1
		&& pairedBookings.All( b => b.Start == new TimeOnly( 9, 0 ) && b.End == new TimeOnly( 10, 30 ) && b.ProgramLevelKey == "L1"
			&& b.CourtDisplay == "Quickstart II 9:45am-10:30am" && b.Series!.CourtDisplay == b.CourtDisplay && b.Segments.Count == 1 ),
		"Quickstart saves one 90-minute booking per date, with an automatic Court Display line that survives a retry." );

	var manual = new BookingSave.Input( "2026-12-03", 720, 780, "Program", [ new( 720, [ quickstartCourt.Number ] ) ], [], false, null, gapped.Name,
		null, null, null, true, ProgramId: gapped.Id, ScheduleKey: schedule.Key, LevelKey: "L1" );
	var manualResult = await BookingSave.SaveAsync( db, new NoEmail(), site, manual, "verify", now, true );
	Check( manualResult.Saved is not null && !( await client.GetStringAsync( path ) ).Contains( quarterWarning ),
		"A linked manual booking covering the first unaligned class removes the program warning." );

	var seasonEnd = new DateOnly( 2026, 12, 31 );
	var season = await ScheduleAsync( from: tuesday, through: seasonEnd, programId: openSeason.Id, selectedCourts: [ quickstartCourt.Number ] );
	var seasonRow = Regex.Match( await client.GetStringAsync( path ), """<tr [^>]*data-name="Open Season Demo">.*?</tr>""", RegexOptions.Singleline ).Value;
	Check( season.GetProperty( "booked" ).GetInt32() == 3 && season.GetProperty( "status" ).GetString() == "Complete"
		&& Regex.IsMatch( seasonRow, """data-submenu-toggle[^>]*disabled="disabled"[^>]*>.*?<span data-submenu-label>Schedule \(Complete\)</span>""", RegexOptions.Singleline )
		&& ScheduleChoices( seasonRow ).Single().Disabled
		&& await db.Bookings.CountAsync( b => b.SeriesId == openSeed.SeriesId ) == 5
		&& await db.Bookings.AnyAsync( b => b.Id == exception.Id && b.Type == BookingType.PrivateLesson && b.Start == new TimeOnly( 18, 0 ) ),
		"Completing the default date range extends the matching series and preserves a one-off changed to a private lesson." );
	await ScheduleAsync( from: tuesday, through: seasonEnd, programId: changedCourts.Id, selectedCourts: [ otherCourt.Number ] );
	Check( await db.BookingSeries.CountAsync( s => s.SiteProgramId == changedCourts.Id ) == 2
		&& await db.Bookings.CountAsync( b => b.SeriesId == changedSeed.SeriesId ) == 1, "Changing courts for remaining dates creates a separate series." );
	await ScheduleAsync( from: tuesday, through: seasonEnd, programId: ambiguous.Id, selectedCourts: [ quickstartCourt.Number ] );
	Check( await db.BookingSeries.CountAsync( s => s.SiteProgramId == ambiguous.Id ) == 3
		&& await db.Bookings.CountAsync( b => b.SeriesId == firstAmbiguous.SeriesId || b.SeriesId == secondAmbiguous.SeriesId ) == 2,
		"Two matching series on the same court leave the remaining dates in a new series." );
	Console.WriteLine( "PASS: Auto Schedule by level, first missing date, imported bookings, changed courts, conflicts and series edits." );

	var editor = $"/admin/indoor/programs/program/{juniors.Id}";
	async Task SaveNamesAsync( string url, Dictionary<string, string> fields )
	{
		var token = Regex.Match( await client.GetStringAsync( url ), "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"" );
		fields[ "__RequestVerificationToken" ] = WebUtility.HtmlDecode( token.Groups[ 1 ].Value );
		using var response = await client.PostAsync( url, new FormUrlEncodedContent( fields ) );
		response.EnsureSuccessStatusCode();
	}

	var names = new Dictionary<string, string> { [ "Input.Name" ] = juniors.Name, [ "Input.Membership" ] = "NotRequired",
		[ "Input.MediumName" ] = "Junior Dev", [ "Input.ShortName" ] = "JD" };
	await SaveNamesAsync( editor, names );
	await SaveNamesAsync( editor + "/levels", new()
	{
		[ "Input.Levels[0].Key" ] = "L1", [ "Input.Levels[0].Name" ] = "Beginner",
		[ "Input.Levels[0].MediumName" ] = "Beginners", [ "Input.Levels[0].ShortName" ] = "Beg",
		[ "Input.Levels[1].Key" ] = "L2", [ "Input.Levels[1].Name" ] = "Advanced",
		[ "Input.Levels[1].MediumName" ] = "Adv",
		[ "Input.Levels[2].Key" ] = "L3", [ "Input.Levels[2].Name" ] = "Unused"
	} );
	var named = await db.SitePrograms.AsNoTracking().SingleAsync( p => p.Id == juniors.Id );
	Check( named.MediumName == "Junior Dev" && named.ShortName == "JD" && named.Levels[ 0 ].MediumName == "Beginners" && named.Levels[ 0 ].ShortName == "Beg",
		"The program and level editors save both lengths of name." );
	var programTimes = Rtc.Web.Pages.Programs.ClassTimes.For( named, named.Schedules[ 0 ], false, blocked.DayOfWeek, new Dictionary<string, string?>(), "" );
	Check( programTimes.Columns.SequenceEqual( [ "Beginners", "Adv" ] ), "Public Weekly Hours uses the level's medium name." );

	async Task CheckCourtNamesAsync( string programName )
	{
		var expected = new[] { $"{programName} - Beg", $"{programName} - Adv" };
		var staff = await StaffBookings.ListAsync( db, site.Id, blocked );
		var publicBookings = await PublicBookingView.ListAsync( db, site.Id, blocked );
		Check( expected.All( title => staff.Any( b => b.Title == title ) && publicBookings.Any( b => b.Label == title ) ),
			$"Staff and public booking displays resolve names as {programName}." );
	}
	await CheckCourtNamesAsync( "JD" );
	names[ "Input.ShortName" ] = "";
	await SaveNamesAsync( editor, names );
	await CheckCourtNamesAsync( "Junior Dev" );
	names[ "Input.MediumName" ] = "";
	await SaveNamesAsync( editor, names );
	await CheckCourtNamesAsync( juniors.Name );
	var bookingPicker = ( await BookingDialog.LoadAsync( db, site, blocked, now, true ) ).Programs.SelectMany( g => g.Items );
	Check( bookingPicker.Any( c => c.ProgramId == juniors.Id && c.Name == juniors.Name && c.Level == "Beginner" ),
		"The booking picker keeps full program and level names." );
	Console.WriteLine( "PASS: medium and short names in program editors, Weekly Hours and bookings." );
}

static async Task BookingCsvFeeChecksAsync( string address, RtcDbContext db )
{
	var booking = await db.Bookings.Include( b => b.Site ).Include( b => b.Players ).SingleAsync( b => b.Id == 1002 );
	var member = booking.Players.Single();
	member.IsMember = false;
	member.Sort = 3;
	booking.Site.BallMachineFeeCents = 500;
	booking.BallMachine = true;
	foreach ( var (id, sort) in new[] { (2, 2), (3, 1) } )
	{
		booking.Players.Add( new BookingPlayer { MemberId = id, Name = $"Guest {sort}", Sort = sort, CourtRateId = member.CourtRateId, RateCents = 2400, GuestFeeCents = 1000 } );
	}
	using var client = new HttpClient { BaseAddress = new Uri( address ) };
	async Task<List<Dictionary<string, string>>> Export( Booking? selection = null )
	{
		var selected = selection ?? booking;
		await db.SaveChangesAsync();
		var csv = await client.GetStringAsync( $"/admin/club/reports/bookings?handler=Csv&location=indoor&period=day&date={selected.Date:yyyy-MM-dd}" );
		using var reader = new Microsoft.VisualBasic.FileIO.TextFieldParser( new StringReader( csv.TrimStart( '\uFEFF' ) ) );
		reader.SetDelimiters( "," );
		var headers = reader.ReadFields()!;
		Check( headers.SequenceEqual( [
			"Booking ID", "Site", "Date", "Start", "End", "Courts", "Type", "Group / Program / Instructor", "Status", "Booking Count",
			"Player", "Member / Guest", "Rate Type", "Court Rate", "Court Fee Pct", "Court Fee", "Visit Fee", "Guest Fee Waived", "Guest Fee", "Payment Method",
			"Ball Machine Rentals", "Ball Machine Fee", "Ball Machine Charged To", "Ball Machine Payment Method", "Closure Reason", "Desk Notes"
		] ), "The Bookings CSV uses the requested column order." );
		var rows = new List<Dictionary<string, string>>();
		var summed = new Dictionary<string, decimal> { ["Booking Count"] = 0, ["Ball Machine Rentals"] = 0, ["Ball Machine Fee"] = 0,
			["Court Fee"] = 0, ["Visit Fee"] = 0, ["Guest Fee"] = 0 };
		var foundFooter = false;
		while ( !reader.EndOfData )
		{
			var row = headers.Zip( reader.ReadFields()! ).ToDictionary( pair => pair.First, pair => pair.Second );
			if ( row["Status"] == "Totals" )
			{
				Check( reader.EndOfData && summed.All( pair => decimal.Parse( row[pair.Key], CultureInfo.InvariantCulture ) == pair.Value ), "The footer totals all six exported columns." );
				foundFooter = true;
				continue;
			}
			foreach ( var key in summed.Keys.ToArray() ) summed[key] += decimal.Parse( row[key], CultureInfo.InvariantCulture );
			if ( row["Booking ID"] == selected.Id.ToString( CultureInfo.InvariantCulture ) ) rows.Add( row );
		}
		Check( foundFooter && csv.ReplaceLineEndings( "\n" ).Contains( "\n\n\"" ), "The Totals row follows a blank CSV line." );
		return rows;
	}
	var charged = await Export();
	Check( charged.Count == 3 && charged.Single( r => r["Ball Machine Fee"] == "5.00" )["Player"] == "Guest 1"
		&& charged.Count( r => r["Ball Machine Rentals"] == "1" ) == 1 && charged.Count( r => r["Booking Count"] == "1" ) == 1,
		"One rental per booking and one fee on the first guest in booking order." );
	Check( charged.Single( r => r["Ball Machine Payment Method"] == "To Collect" )["Ball Machine Charged To"] == "Guest 1"
		&& charged.Count( r => r["Ball Machine Payment Method"] == "" ) == 2,
		"Only the guest assigned the outstanding machine fee shows To Collect." );
	foreach ( var p in booking.Players ) p.PaidBy = PaymentMethod.Cash;
	await db.SaveChangesAsync();
	var unpaid = await PaymentNeeded.ListAsync( db, booking.SiteId, booking.Date );
	Check( unpaid.Single( p => p.BookingId == booking.Id ).Id is null, "The machine remains outstanding after all guests have paid." );
	Check( await PaymentNeeded.SetMachineAsync( db, booking.Site.Code, booking.Id, PaymentMethod.Credit, "desk", DateTime.Now ), "The desk can collect the machine payment separately." );
	var collected = await Export();
	Check( collected.Single( r => r["Player"] == "Guest 1" )["Ball Machine Payment Method"] == "Credit"
		&& collected.All( r => r["Payment Method"] == "Cash" ) && !( await PaymentNeeded.ListAsync( db, booking.SiteId, booking.Date ) ).Any( p => p.BookingId == booking.Id ),
		"The machine payment clears its alert and preserves every player's method." );
	member.IsMember = true;
	var waived = await Export();
	Check( waived.All( r => r["Ball Machine Fee"] == "0.00" ) && waived.Where( r => r["Member / Guest"] == "Guest" ).All( r => r["Court Fee"] == "12.00" ),
		"A No Charge member waives the machine fee for everyone while guests retain their court shares." );
	db.SiteExceptions.Add( new SiteException { SiteId = booking.SiteId, FirstDate = booking.Date, LastDate = booking.Date, Kind = SiteExceptionKind.Closed } );
	var closed = await Export();
	Check( closed.All( r => r["Status"] == "Cancelled by closure" && r["Ball Machine Rentals"] == "0"
		&& r["Court Fee"] == "0.00" && r["Guest Fee"] == "0.00" && r["Ball Machine Fee"] == "0.00" ), "A closure keeps the reservation details and removes all fees and rentals." );
	Console.WriteLine( "PASS: booking CSV fee allocation, court shares, closure status and rental counts." );
	var siteMember = await db.Members.Where( m => m.MergedIntoMemberId == null && m.Memberships.Any( s => s.SiteId == booking.SiteId ) ).FirstAsync();
	var lessonInput = new BookingSave.Input( "2026-12-11", 720, 780, "PrivateLesson", [ new( 720, [ 1 ] ) ],
		[ new( siteMember.Id, null, 0, null, false, null ), new( null, "Lesson Guest", 0, null, false, null ) ], false, null, null, "Tim", null, null, true );
	var lessonResult = await BookingSave.SaveAsync( db, new NoEmail(), booking.Site, lessonInput, "desk", new DateTime( 2026, 12, 1 ), true );
	Check( lessonResult.Saved is not null, "Save a mixed private lesson: " + lessonResult.Problem?.Message );
	var lessonBooking = await db.Bookings.SingleAsync( b => b.Date == new DateOnly( 2026, 12, 11 ) && b.Instructor == "Tim" );
	var students = await Export( lessonBooking );
	Check( students.Single( r => r["Member / Guest"] == "Member" )["Payment Method"] == "Charge to Member"
		&& students.Single( r => r["Member / Guest"] == "Guest" )["Payment Method"] == "To Collect", "Unpaid students use the member and guest collection labels." );
	Check( students.Count == 2 && students.All( r => r["Rate Type"] == "Private Lesson" && r["Guest Fee"] == "0.00" && r["Court Fee Pct"] == "50%" )
		&& students.Single( r => r["Member / Guest"] == "Member" )["Court Fee"] == "40.00" && students.Single( r => r["Member / Guest"] == "Guest" )["Court Fee"] == "45.00",
		"Mixed private lesson shares use member and public lesson prices and include the guest fee." );
	Console.WriteLine( "PASS: private lesson booking and CSV pricing." );
}

static async Task SeedAsync( RtcDbContext db )
{
	var indoor = new Site { Id = 1, Code = "indoor", Name = "Indoor Site", GuestFeeCents = 1000, BallMachineFeeCents = 500 };
	var outdoor = new Site { Id = 2, Code = "outdoor", Name = "Outdoor Site", GuestFeeCents = 800 };
	db.Sites.AddRange( indoor, outdoor );
	var lessonGroup = new PriceGroup { Site = indoor, Name = "Private Lessons", Code = PriceGroup.PrivatesCode };
	foreach ( var (label, cents) in new[] { ("Members, 1 hour", 8000), ("Public, 1 hour", 9000), ("Members, 30 minutes", 4000), ("Public, 30 minutes", 4500) } )
		db.PriceItems.Add( new PriceItem { PriceGroup = lessonGroup, Label = label, PriceCents = cents, Key = LessonPrices.Key( label ) } );
	db.ClubSettings.Add( new ClubSettings() );
	var court = new Court { Site = indoor, Number = 1, Name = "Court 1", Active = true };
	db.Courts.Add( court );
	var rate = new CourtRate { Site = indoor, Name = "Court Time", Kind = CourtRateKind.Standard, HourlyCents = 2400 };
	db.CourtRates.Add( rate );
	var season = new SiteSeason { Site = indoor, Name = "Test Season", FirstDate = new( 2026, 1, 1 ), LastDate = new( 2026, 12, 31 ), BallMachineCount = 1 };
	db.SiteSeasons.Add( season );
	foreach ( var day in Enum.GetValues<DayOfWeek>() ) db.SeasonHours.Add( new SeasonHours { Season = season, Weekday = day, Opens = new( 8, 0 ), Closes = new( 22, 0 ) } );
	var single = new MembershipDue { Id = 1, Site = indoor, Label = "Individual", Period = MembershipPeriod.Month };
	var family = new MembershipDue { Id = 2, Site = indoor, Label = "Family", CoversHousehold = true, Period = MembershipPeriod.Month };
	var outdoorSingle = new MembershipDue { Id = 3, Site = outdoor, Label = "Adult", Period = MembershipPeriod.Season };
	var outdoorFamily = new MembershipDue { Id = 4, Site = outdoor, Label = "Family", CoversHousehold = true, Period = MembershipPeriod.Season };
	db.MembershipDues.AddRange( single, family, outdoorSingle, outdoorFamily );
	var primary = new Member { Id = 100, FirstName = "Primary", LastName = "Member", DisplayMyName = true };
	var dependent = new Member { Id = 101, FirstName = "Dependent", LastName = "Member", Email = "dependent@example.test", Phone = "555-0123" };
	var outside = new Member { Id = 102, FirstName = "Outdoor", LastName = "Only", DisplayMyName = true };
	var unassigned = new Member { Id = 103, FirstName = "Unassigned", LastName = "Household" };
	db.Members.AddRange( primary, dependent, outside, unassigned );
	db.Memberships.AddRange(
		new Membership { Member = primary, Site = indoor, MembershipDue = family, IsPrimary = true },
		new Membership { Member = dependent, Site = indoor, MembershipDue = family, PrimaryMember = primary, NoCharge = true },
		new Membership { Member = outside, Site = outdoor, MembershipDue = outdoorSingle, NoCharge = true },
		new Membership { Member = unassigned, Site = indoor, MembershipDue = family },
		new Membership { Member = unassigned, Site = outdoor, MembershipDue = outdoorFamily, IsPrimary = true }
	);
	await db.SaveChangesAsync();

	for ( var i = 1; i <= 30; i++ )
	{
		var guest = new Member { Id = i, FirstName = i == 1 ? "=Formula,\"Name\"" : "Guest", LastName = $"Person{i:00}", Email = $"guest{i}@example.test", Phone = "555-0100" };
		db.Members.Add( guest );
		AddVisit( guest, new( 2026, 11, 30 ), 9, 1000, i == 1, i == 2 ? PaymentMethod.Cash : null );
	}
	var oldGuest = new Member { Id = 31, FirstName = "Older", LastName = "Visit" };
	var oldest = new Member { Id = 32, FirstName = "Oldest", LastName = "Visit" };
	db.Members.AddRange( oldGuest, oldest );
	AddVisit( oldGuest, new( 2026, 11, 20 ), 9, 1000 );
	AddVisit( oldest, new( 2026, 10, 1 ), 9, 1000 );
	AddVisit( primary, new( 2026, 11, 30 ), 9, 0, isMember: true );
	AddVisit( dependent, new( 2026, 11, 26 ), 9, 0, isMember: true );
	AddVisit( dependent, new( 2026, 11, 27 ), 9, 0, isMember: true );
	AddVisit( dependent, new( 2026, 11, 29 ), 9, 0, isMember: true, moved: true );
	AddVisit( outside, new( 2026, 11, 30 ), 9, 1000 );
	var edge = db.Members.Local.Single( m => m.Id == 3 );
	AddVisit( edge, new( 2026, 11, 25 ), 9, 700 );
	AddVisit( edge, new( 2026, 11, 24 ), 9, 600 );
	AddVisit( edge, new( 2026, 12, 1 ), 9, 1000 );
	AddVisit( edge, new( 2026, 12, 1 ), 20, 1000 );
	AddVisit( edge, new( 2026, 12, 2 ), 9, 1000 );
	AddVisit( edge, new( 2026, 11, 28 ), 9, 1000, moved: true );
	AddVisit( edge, new( 2026, 11, 27 ), 9, 1000 );
	db.SiteExceptions.Add( new SiteException { Site = indoor, FirstDate = new( 2026, 11, 27 ), LastDate = new( 2026, 11, 27 ), Kind = SiteExceptionKind.Closed, Reason = "Closed" } );
	await db.SaveChangesAsync();

	var outdoorRate = new CourtRate { Site = outdoor, Name = "Outdoor Court Time", Kind = CourtRateKind.Standard, HourlyCents = 2400 };
	db.CourtRates.Add( outdoorRate );
	for ( var i = 0; i < 27; i++ )
	{
		var site = i == 1 ? outdoor : indoor;
		var booking = new Booking
		{
			Id = 1000 + i, Site = site, Date = new DateOnly( 2026, 12, 10 ).AddDays( -i / 2 ),
			Start = new( i % 3 == 0 ? 16 : 15, 0 ), End = new( i % 3 == 0 ? 17 : 16, 30 ),
			Type = i == 0 ? BookingType.PrivateLesson : BookingType.Reservation, Instructor = i == 0 ? "Coach Example" : null,
			CreatedBy = "verify", MovedInside = i == 4
		};
		var ownCourt = new Court { Site = site, Number = i + 2, Name = $"Court {i + 2}", Active = true };
		booking.Segments.Add( new() { Court = ownCourt, Start = booking.Start, End = booking.End } );
		if ( i == 0 ) booking.Segments.Add( new() { Court = court, Start = booking.Start, End = booking.End } );
		foreach ( var segment in booking.Segments )
		{
			if ( !booking.MovedInside ) segment.FillSlots( booking.Date );
		}
		booking.Players.Add( new() { Member = primary, Name = "Primary Member", IsMember = true, CourtRate = i == 1 ? outdoorRate : rate } );
		if ( i < 2 ) booking.Players.Add( new() { Member = dependent, Name = "Dependent Member", IsMember = true, CourtRate = i == 1 ? outdoorRate : rate, Sort = 1 } );
		db.Bookings.Add( booking );
	}
	db.Bookings.Add( new Booking
	{
		Site = indoor, Date = new( 2026, 12, 20 ), Start = new( 9, 0 ), End = new( 10, 0 ), Type = BookingType.Pct, CreatedBy = "verify",
		PctGroup = new() { Site = indoor, Name = "Activity PCT", Members = [ new() { MemberId = 100 }, new() { MemberId = 101 } ] }
	} );
	await db.SaveChangesAsync();

	void AddVisit( Member member, DateOnly date, int hour, int fee, bool waived = false, PaymentMethod? paid = null, bool isMember = false, bool moved = false )
	{
		var booking = new Booking { Site = indoor, Date = date, Start = new( hour, 0 ), End = new( hour + 1, 0 ), Type = BookingType.Reservation, CreatedBy = "verify", MovedInside = moved };
		var segment = new BookingSegment { Booking = booking, Court = court, Start = booking.Start, End = booking.End };
		booking.Segments.Add( segment );
		// Different test bookings share a time, but the schema requires unique court slots.
		var ownCourt = new Court { Site = indoor, Number = 100 + db.Bookings.Local.Count, Name = "Test Court", Active = true };
		db.Courts.Add( ownCourt );
		segment.Court = ownCourt;
		segment.FillSlots( date );
		booking.Players.Add( new BookingPlayer { Member = member, Name = $"{member.FirstName} {member.LastName}", IsMember = isMember, CourtRate = rate, RateCents = 2400, GuestFeeCents = fee, GuestFeeWaived = waived, PaidBy = paid } );
		db.Bookings.Add( booking );
	}
}

static async Task MembershipSchemaChecksAsync( RtcDbContext db )
{
	foreach ( var (due, error) in new (int? Due, int Error)[] { ( null, 1299 ), ( -1, 787 ) } )
	{
		try
		{
			await db.Database.ExecuteSqlInterpolatedAsync( $"INSERT INTO Membership (MemberId, SiteId, MembershipDueId, NoCharge) VALUES (3, 1, {due}, 0)" );
			Check( false, "A membership must reference an existing due." );
		}
		catch ( Microsoft.Data.Sqlite.SqliteException ex ) when ( ex.SqliteExtendedErrorCode == error )
		{
		}
	}
}

static async Task QueryChecksAsync( RtcDbContext db )
{
	var now = new DateTime( 2026, 12, 1, 12, 0, 0 );
	var seven = GuestAudit.Query( db, now, "7", null );
	Check( await seven.CountAsync() == 31, "Seven-day guest count, including Outdoor-only member." );
	var edge = await seven.SingleAsync( r => r.MemberId == 3 );
	Check( edge.Visits == 3 && edge.FeesCents == 2700, "Boundaries, future visits, moved and closed bookings." );
	Check( ( await seven.SingleAsync( r => r.MemberId == 1 ) ).FeesCents == 0, "Waived fee excluded from totals." );
	Check( ( await seven.SingleAsync( r => r.MemberId == 2 ) ).PaidCents == 1000, "Paid guest fee recorded." );
	Check( await GuestAudit.Query( db, now, "30", null ).CountAsync() == 32, "30-day guest count." );
	Check( await GuestAudit.Query( db, now, "all", null ).CountAsync() == 33, "All guests excludes future visits." );
	Check( await GuestAudit.Query( db, now, "7", "GUEST3@example.test" ).CountAsync() == 1, "Database email filter ignores case." );
	Check( await GuestAudit.Query( db, now, "7", "%" ).CountAsync() == 0, "Literal wildcard filter." );
	Check( await seven.Take( 25 ).CountAsync() == 25 && await seven.Skip( 25 ).CountAsync() == 6, "25-person database paging." );
	var indoorPlayers = await BookingMembers.SearchAsync( db, "Outdoor Only", new( 2026, 12, 1 ), 1 );
	var outdoorPlayers = await BookingMembers.SearchAsync( db, "Outdoor Only", new( 2026, 12, 1 ), 2 );
	Check( indoorPlayers.Single().Guest && !outdoorPlayers.Single().Guest, "Membership status belongs to the booking site." );
	Check( !indoorPlayers.Single().NoCharge && outdoorPlayers.Single().NoCharge, "No Charge belongs to the booking site." );
	Check( !await db.Memberships.AnyAsync( m => m.MemberId == 102 && m.SiteId == 1 ), "Searching a missing site membership does not create it." );
	var publicBookings = await PublicBookingView.ListAsync( db, 1, new( 2026, 11, 30 ) );
	Check( publicBookings.Any( b => b.Names.Contains( "Primary Member" ) ) && publicBookings.All( b => !b.Names.Contains( "Outdoor Only" ) ), "Public names require member status on that booking, not membership at the other site." );
	Console.WriteLine( "PASS: SQLite guest query and site membership picker." );
}

static async Task ClosureChecksAsync( RtcDbContext db )
{
	await using var transaction = await db.Database.BeginTransactionAsync();
	var date = new DateOnly( 2026, 11, 30 );
	var cases = new (SiteExceptionKind Kind, TimeOnly? Opens, TimeOnly? Closes, int Visits)[]
	{
		( SiteExceptionKind.Special, new( 8, 0 ), new( 9, 0 ), 2 ),
		( SiteExceptionKind.Special, new( 9, 0 ), new( 10, 0 ), 3 ),
		( SiteExceptionKind.Special, new( 10, 0 ), new( 11, 0 ), 2 ),
		( SiteExceptionKind.Special, new( 9, 0 ), new( 9, 15 ), 2 ),
		( SiteExceptionKind.Extra, new( 9, 15 ), new( 10, 0 ), 3 ),
		( SiteExceptionKind.Closed, new( 9, 30 ), new( 10, 0 ), 2 )
	};
	foreach ( var item in cases )
	{
		db.SiteExceptions.Add( new SiteException { SiteId = 1, FirstDate = date, LastDate = date, Kind = item.Kind, Opens = item.Opens, Closes = item.Closes, Reason = "Verify" } );
		await db.SaveChangesAsync();
		var count = ( await GuestAudit.Query( db, new( 2026, 12, 1, 12, 0, 0 ), "7", "guest3@example.test" ).SingleAsync() ).Visits;
		var hours = ( await SiteHours.LoadAsync( db, date, date ) ).For( 1, date );
		var open = hours.Ranges.Any( r => r.Opens <= new TimeOnly( 9, 0 ) && r.Closes >= new TimeOnly( 10, 0 ) );
		Check( count == item.Visits && count == ( open ? 3 : 2 ), "Guest Audit and SiteHours agree on overlapping special, extra and partial closure hours." );
	}
	await transaction.RollbackAsync();
	db.ChangeTracker.Clear();
	Console.WriteLine( "PASS: report exclusions agree with site hours." );
}

static async Task BookingChecksAsync( RtcDbContext db )
{
	var site = await db.Sites.SingleAsync( s => s.Id == 1 );
	var rate = await db.CourtRates.SingleAsync( r => r.SiteId == 1 );
	var now = new DateTime( 2026, 12, 1, 12, 0, 0 );
	var input = new BookingSave.Input( "2026-12-01", 780, 840, null, [ new( 780, [ 1 ] ) ], [ new( 102, null, rate.Id, null, false, null ) ], false, null, null, null, null, null, true );
	var invalid = await BookingSave.SaveAsync( db, new NoEmail(), site, input with { Players = [ new( 102, null, -1, null, false, null ) ] }, "verify@example.test", now, true );
	Check( invalid.Saved is null && !await db.Memberships.AnyAsync( m => m.MemberId == 102 && m.SiteId == 1 ), "A failed booking does not create the missing site row." );
	var saved = await BookingSave.SaveAsync( db, new NoEmail(), site, input, "verify@example.test", now, true );
	Check( saved.Saved is not null, "Save an Outdoor-only member's Indoor booking: " + saved.Problem?.Message );
	var player = await db.BookingPlayers.SingleAsync( p => p.MemberId == 102 && p.Booking.Date == new DateOnly( 2026, 12, 1 ) );
	Check( !player.IsMember && player.GuestFeeCents == 1000, "Booking saves site-based guest status and fee." );
	Check( !await db.Memberships.AnyAsync( m => m.MemberId == 102 && m.SiteId == 1 ), "A successful guest booking does not create a membership." );
	var loaded = await BookingDialog.LoadBookingAsync( db, site, player.BookingId, now, true );
	Check( loaded!.Booking!.Players.Single().NoCharge == false, "Editing a booking uses No Charge at its own site." );
	site.GuestFeeCents = 1500;
	await db.SaveChangesAsync();
	var edited = await BookingSave.SaveAsync( db, new NoEmail(), site, input with { BookingId = player.BookingId, Notes = "Unrelated edit" }, "verify@example.test", now, true );
	Check( edited.Saved is not null && player.GuestFeeCents == 1000, "Editing a guest booking preserves its fee snapshot after prices change." );
	var machine = input with { BookingId = player.BookingId, BallMachine = true, MachinePayment = "Credit" };
	var paid = await BookingSave.SaveAsync( db, new NoEmail(), site, machine, "desk", now, true );
	Check( paid.Saved is not null && player.Booking.BallMachinePaidBy == PaymentMethod.Credit && player.PaidBy is null && player.Booking.BallMachineFeeCents == 500,
		"The booking dialog records the machine payment separately at the reserved price." );
	var mixed = machine with { Players = [ .. input.Players, new( 100, null, rate.Id, null, false, null ) ] };
	var withMember = await BookingSave.SaveAsync( db, new NoEmail(), site, mixed, "desk", now, true );
	Check( withMember.Saved is not null && player.Booking.BallMachinePaidBy is null && player.Booking.MachineCharge( 500 ) == 0, "Adding a member removes the machine fee and ignores a stale payment control." );
	var alerts = ( await PaymentNeeded.ListAsync( db, site.Id, player.Booking.Date ) ).Where( p => p.BookingId == player.BookingId ).ToList();
	Check( alerts.Count == 1 && alerts[0].Id == player.Id, $"A mixed reservation should list only its guest; Payment Needed listed: {string.Join( ", ", alerts.Select( p => p.Name ) )}." );
	Check( await PaymentNeeded.SetAsync( db, site.Code, player.Id, PaymentMethod.Cash, "desk", now )
		&& !( await PaymentNeeded.ListAsync( db, site.Id, player.Booking.Date ) ).Any( p => p.BookingId == player.BookingId ),
		"Collecting the guest's payment clears the reservation alert without collecting from the member." );
	var guestsAgain = await BookingSave.SaveAsync( db, new NoEmail(), site, machine with { MachinePayment = null }, "desk", now, true );
	Check( guestsAgain.Saved is not null && player.Booking.BallMachinePaidBy is null && player.Booking.MachineCharge( 500 ) == 500, "Removing the member restores an unpaid guest rental." );
	Console.WriteLine( "PASS: booking saves preserve site guest status and historical fees." );
}

static async Task BookingAuditChecksAsync( RtcDbContext db )
{
	db.ChangeTracker.Clear();
	var site = await db.Sites.SingleAsync( s => s.Id == 1 );
	var rate = await db.CourtRates.SingleAsync( r => r.SiteId == 1 );
	var start = await db.BookingAudits.MaxAsync( a => (int?)a.Id ) ?? 0;
	db.Courts.Add( new Court { SiteId = 1, Number = 950, Name = "Court 950", Active = true } );
	await db.SaveChangesAsync();
	var now = new DateTime( 2026, 12, 1, 12, 0, 0 );
	const string account = "Desk Person (desk@example.test)";
	var reservation = new BookingSave.Input( "2026-12-20", 600, 660, null, [ new( 600, [ 950 ] ) ], [ new( 102, null, rate.Id, null, false, "Cash" ) ], false, null, null, null, null, null, true );
	async Task<Booking> Latest() => await db.Bookings.AsNoTracking().OrderByDescending( b => b.Id ).FirstAsync();
	async Task<List<BookingAudit>> AuditsAfter( int mark ) => await db.BookingAudits.AsNoTracking().Where( a => a.Id > mark ).ToListAsync();
	var mark = await db.BookingAudits.MaxAsync( a => (int?)a.Id ) ?? 0;

	Check( ( await BookingSave.SaveAsync( db, new NoEmail(), site, reservation, "desk@example.test", now, true, account ) ).Saved is not null, "Audit check reservation saves." );
	var single = await Latest();
	db.ChangeTracker.Clear();
	var deleted = await BookingSave.DeleteAsync( db, site, single.Id, BookingRepeat.Scope.One, "desk@example.test", now, false, account, "  Rain  " );
	var audits = await AuditsAfter( mark );
	Check( deleted.Problem is null && !await db.Bookings.AnyAsync( b => b.Id == single.Id ) && !await db.BookingSegments.AnyAsync( s => s.BookingId == single.Id )
		&& !await db.BookingPlayers.AnyAsync( p => p.BookingId == single.Id ) && !await db.BookingSlots.AnyAsync( s => s.Court.Number == 950 ),
		"Deleting a booking removes it with its segments, slots and players." );
	Check( audits.Count == 1 && audits[0] is { Action: BookingAuditAction.Deleted, ByClosure: false, Account: account, Reason: "Rain", Courts: "950", Type: "Reservation", ThroughDate: null }
		&& audits[0].Date == new DateOnly( 2026, 12, 20 ) && audits[0].Details == "Players: Outdoor Only (Guest, Court Time, paid Cash); Ball machines: 0",
		"A single delete writes one Deleted row: " + string.Join( " | ", audits.Select( a => a.Details ) ) );

	db.ChangeTracker.Clear();
	mark = await db.BookingAudits.MaxAsync( a => (int?)a.Id ) ?? 0;
	await BookingSave.SaveAsync( db, new NoEmail(), site, reservation, "desk@example.test", now, true, account );
	var waived = await Latest();
	db.ChangeTracker.Clear();
	var waive = await BookingSave.SaveAsync( db, new NoEmail(), site, reservation with { BookingId = waived.Id, Players = [ new( 102, null, rate.Id, null, true, null ) ] }, "desk@example.test", now, true, account );
	audits = await AuditsAfter( mark );
	Check( waive.Saved is not null && audits.Count == 1 && audits[0].Action == BookingAuditAction.ChargeReduced
		&& audits[0].Details == "Outdoor Only: Guest Fee waived; Outdoor Only: Paid unchecked (was Cash)", "Waiving a guest fee writes ChargeReduced: " + string.Join( " | ", audits.Select( a => a.Details ) ) );
	db.ChangeTracker.Clear();
	mark = await db.BookingAudits.MaxAsync( a => (int?)a.Id ) ?? 0;
	var raised = await BookingSave.SaveAsync( db, new NoEmail(), site, reservation with { BookingId = waived.Id, Players = [ new( 102, null, rate.Id, null, true, "Credit" ), new( 100, null, rate.Id, null, false, null ) ] }, "desk@example.test", now, true, account );
	Check( raised.Saved is not null && ( await AuditsAfter( mark ) ).Count == 0, "Adding a player or a payment writes no audit row." );

	db.ChangeTracker.Clear();
	var rescheduled = await BookingSave.SaveAsync( db, new NoEmail(), site, reservation with { Date = "2026-12-21", Start = 660, End = 720, Segments = [ new( 660, [ 950 ] ) ], Replaces = waived.Id }, "desk@example.test", now, true, account );
	var moved = await db.Bookings.AsNoTracking().Include( b => b.Segments ).ThenInclude( s => s.Slots ).SingleOrDefaultAsync( b => b.Id == waived.Id );
	Check( rescheduled.Saved is not null && moved is { Date.Day: 21, Start.Hour: 11 } && moved.Segments.SelectMany( s => s.Slots ).All( s => s.Date == moved.Date )
		&& !await db.Bookings.AnyAsync( b => b.Date == new DateOnly( 2026, 12, 20 ) && b.Segments.Any( s => s.Court.Number == 950 ) ),
		"Reschedule moves the booking in place, keeping its id: " + rescheduled.Problem?.Message );

	db.ChangeTracker.Clear();
	var rain = new Booking { SiteId = 1, Date = new( 2026, 12, 22 ), Start = new( 9, 0 ), End = new( 10, 0 ), Type = BookingType.Program, ProgramName = "Rain Class", CreatedBy = "verify", RainFromBookingId = waived.Id };
	db.Bookings.Add( rain );
	await db.SaveChangesAsync();
	db.ChangeTracker.Clear();
	await BookingSave.DeleteAsync( db, site, waived.Id, BookingRepeat.Scope.One, "desk@example.test", now, false, account );
	Check( ( await db.Bookings.AsNoTracking().SingleAsync( b => b.Id == rain.Id ) ).RainFromBookingId is null, "Deleting a rained-out booking clears the rain link." );

	db.ChangeTracker.Clear();
	mark = await db.BookingAudits.MaxAsync( a => (int?)a.Id ) ?? 0;
	var weekly = new BookingSave.Input( "2026-12-06", 600, 660, "Pct", [ new( 600, [ 950 ] ) ], [], false, null, null, null, null, null, true, RepeatUntil: "2026-12-27" );
	Check( ( await BookingSave.SaveAsync( db, new NoEmail(), site, weekly, "desk@example.test", now, true, account ) ).Saved is not null, "Audit check series saves." );
	var series = await db.Bookings.AsNoTracking().Where( b => b.SeriesId != null && b.Segments.Any( s => s.Court.Number == 950 ) ).OrderBy( b => b.Date ).ToListAsync();

	db.ChangeTracker.Clear();
	var one = await BookingSave.SaveAsync( db, new NoEmail(), site, weekly with { Date = "2026-12-13", Start = 660, End = 720, Segments = [ new( 660, [ 950 ] ) ], Notes = "This one", BookingId = series[1].Id, Scope = "one", RepeatUntil = null }, "desk@example.test", now, true, account );
	var afterOne = await db.Bookings.AsNoTracking().Where( b => b.SeriesId == series[0].SeriesId ).OrderBy( b => b.Date ).ToListAsync();
	Check( one.Saved is not null && afterOne.Count == 4 && afterOne[1] is { Start.Hour: 11, Notes: "This one" } && afterOne.Where( b => b.Id != series[1].Id ).All( b => b.Start.Hour == 10 && b.Notes is null ),
		"Edit This One changes only that date, which stays in its series: " + one.Problem?.Message );
	db.ChangeTracker.Clear();
	var follow = await BookingSave.SaveAsync( db, new NoEmail(), site, weekly with { Date = "2026-12-20", Start = 780, End = 840, Segments = [ new( 780, [ 950 ] ) ], Notes = "From here", BookingId = series[2].Id, Scope = "following", RepeatUntil = null }, "desk@example.test", now, true, account );
	var afterFollow = await db.Bookings.AsNoTracking().Where( b => b.SeriesId == series[0].SeriesId ).OrderBy( b => b.Date ).ToListAsync();
	Check( follow.Saved is { Following: 1 } && afterFollow.Select( b => b.Notes ).SequenceEqual( [ null, "This one", "From here", "From here" ] ) && afterFollow[2].Start.Hour == 10 && afterFollow[3].Start.Hour == 10,
		"Edit This and All That Follow changes only Desk Notes from that date on: " + follow.Problem?.Message );
	db.ChangeTracker.Clear();
	var dragged = await BookingMove.MoveAsync( db, new NoEmail(), site, new BookingMove.Input( series[0].Id, 720, [ 950 ], true ), "desk@example.test", now, true, account );
	Check( dragged.Problem is not null && ( await db.Bookings.AsNoTracking().SingleAsync( b => b.Id == series[0].Id ) ).Start.Hour == 10, "A series booking can't be dragged." );

	db.ChangeTracker.Clear();
	await BookingSave.DeleteAsync( db, site, series[1].Id, BookingRepeat.Scope.Following, "desk@example.test", now, false, account, "Season ends early" );
	audits = await AuditsAfter( mark );
	var rule = await db.BookingSeries.AsNoTracking().SingleOrDefaultAsync( s => s.Id == series[0].SeriesId );
	Check( series.Count == 4 && audits.Count == 1 && audits[0] is { Reason: "Season ends early", Courts: "950", Type: "Permanent Court Time", GroupProgramInstructor: "No Group" }
		&& audits[0].Date == new DateOnly( 2026, 12, 13 ) && audits[0].ThroughDate == new DateOnly( 2026, 12, 27 )
		&& audits[0].Details == "3 bookings, Dec 13, 2026 to Dec 27, 2026; Courts 950; Players: none; Ball machines: 0"
		&& await db.Bookings.CountAsync( b => b.SeriesId == series[0].SeriesId ) == 1 && rule?.LastDate == new DateOnly( 2026, 12, 12 ),
		"Deleting a series from a date writes one row and ends the series: " + string.Join( " | ", audits.Select( a => a.Details ) ) );
	db.ChangeTracker.Clear();
	await BookingSave.DeleteAsync( db, site, series[0].Id, BookingRepeat.Scope.One, "desk@example.test", now, false, account );
	Check( !await db.BookingSeries.AnyAsync( s => s.Id == series[0].SeriesId ), "A series goes with its last booking." );

	db.ChangeTracker.Clear();
	await BookingSave.SaveAsync( db, new NoEmail(), site, reservation with { Date = "2026-12-23" }, "desk@example.test", now, true, account );
	var loose = await Latest();
	db.ChangeTracker.Clear();
	var drop = await BookingMove.MoveAsync( db, new NoEmail(), site, new BookingMove.Input( loose.Id, 720, [ 950 ], true ), "desk@example.test", now, true, account );
	Check( drop.Moved is not null && ( await db.Bookings.AsNoTracking().SingleAsync( b => b.Id == loose.Id ) ).Start.Hour == 12, "A single booking still drags: " + drop.Problem?.Message );

	db.ChangeTracker.Clear();
	await BookingSave.SaveAsync( db, new NoEmail(), site, reservation, "desk@example.test", now, true, account );
	var closedOver = await Latest();
	db.ChangeTracker.Clear();
	mark = await db.BookingAudits.MaxAsync( a => (int?)a.Id ) ?? 0;
	var closing = await BookingSave.SaveAsync( db, new NoEmail(), site, reservation with { Type = "Closed", Players = [], Reason = "Net repair" }, "desk@example.test", now, true, account );
	audits = await AuditsAfter( mark );
	Check( closing.Saved is not null && !await db.Bookings.AnyAsync( b => b.Id == closedOver.Id ) && audits.Count == 1
		&& audits[0] is { Action: BookingAuditAction.Deleted, ByClosure: true, Reason: "Net repair", Type: "Reservation" },
		"A Closed booking deletes what it covers with one closure row: " + closing.Problem?.Message );

	db.ChangeTracker.Clear();
	await db.Bookings.Where( b => b.Id == rain.Id || b.Segments.Any( s => s.Court.Number == 950 ) ).ExecuteDeleteAsync();
	await db.Courts.Where( c => c.Number == 950 ).ExecuteDeleteAsync();
	await db.BookingAudits.Where( a => a.Id > start ).ExecuteDeleteAsync();
	Console.WriteLine( "PASS: booking deletes, audit rows, Reschedule in place, series scopes and drag." );
}

static async Task DropInChecksAsync( RtcDbContext db )
{
	db.ChangeTracker.Clear();
	var now = new DateTime( 2026, 12, 8, 18, 30, 0 );
	var site = await db.Sites.SingleAsync( s => s.Id == 1 );
	var program = new SiteProgram { SiteId = site.Id, Name = "Tuesday Drill", Slug = "tuesday-drill", RecordDropInNames = true, PriceCents = 1800, PublicPriceCents = 2800, PriceUnit = "Visit" };
	var member = new Member { FirstName = "Tuesday", LastName = "Member", DisplayMyName = true };
	var guest = new Member { FirstName = "Tuesday", LastName = "Visitor" };
	db.Members.AddRange( member, guest );
	db.Memberships.Add( new Membership { SiteId = site.Id, Member = member, MembershipDueId = 1 } );
	db.SitePrograms.Add( program );
	await db.SaveChangesAsync();
	var input = new BookingSave.Input( "2026-12-08", 1050, 1140, "Program", [ new( 1050, [ 1 ] ) ], [], false, null, null, null, null, null, true, ProgramId: program.Id, RepeatUntil: "2026-12-22" );
	var created = await BookingSave.SaveAsync( db, new NoEmail(), site, input, "admin", now, true );
	Check( created.Saved != null, "Reserve a recurring drop-in without players: " + created.Problem?.Message );
	var classes = await db.Bookings.Where( b => b.SiteProgramId == program.Id ).OrderBy( b => b.Date ).ToListAsync();
	BookingSave.PlayerInput Person( int id ) => new( id, null, 0, null, false, null );
	var edit = input with { BookingId = classes[0].Id, Scope = "one", Players = [ Person( member.Id ), Person( guest.Id ) ] };
	var saved = await BookingSave.SaveAsync( db, new NoEmail(), site, edit, "desk", now, false );
	Check( saved.Saved != null, "Take roll after start: " + saved.Problem?.Message );
	db.ChangeTracker.Clear();
	var actual = await db.BookingPlayers.Where( p => p.Booking.SiteProgramId == program.Id ).OrderByDescending( p => p.IsMember ).ToListAsync();
	Check( actual.Count == 2 && actual.All( p => p.BookingId == classes[0].Id && p.GuestFeeCents == 0 && !p.GuestFeeWaived && p.CourtRateId == null ) && actual[0].RateCents == 1800 && actual[1].RateCents == 2800, "Only the attended occurrence gets flat member/public charges, without guest fees." );
	Check( ( await PublicBookingView.ListAsync( db, site.Id, classes[0].Date ) ).Single( b => b.BookingId == classes[0].Id ).Names.Count == 0, "Class attendance is never public." );
	Check( await BookingVisits.Query( db, now ).CountAsync( p => p.BookingId == classes[0].Id && !p.IsMember ) == 1, "The drop-in guest counts as a visit." );
	var unpaid = await PaymentNeeded.ListAsync( db, site.Id, classes[0].Date );
	Check( unpaid.Single( p => p.BookingId == classes[0].Id ).Id == actual[1].Id && await PaymentNeeded.SetAsync( db, site.Code, actual[1].Id, PaymentMethod.Credit, "desk", now ), "Payment Needed lists and collects only the drop-in guest's payment." );
	var later = now.AddDays( 1 );
	var past = await BookingDialog.LoadBookingAsync( db, site, classes[0].Id, later, false );
	Check( past?.AppendOnly == true && past.Booking?.Players.Count == 2, "Past day staff see attendance-only editing." );
	var denied = await BookingSave.SaveAsync( db, new NoEmail(), site, edit with { Players = [], Notes = "Denied" }, "desk", later, false );
	Check( denied.Problem != null, "Past desk staff cannot remove attendance or change booking fields." );
	await db.SitePrograms.Where( p => p.Id == program.Id ).ExecuteUpdateAsync( s => s.SetProperty( p => p.PublicPriceCents, (int?)null ) );
	db.ChangeTracker.Clear();
	var add = await BookingSave.AppendAttendanceAsync( db, site, new( classes[0].Id, [ Person( guest.Id ), new( null, "Dropin Visitor", 0, null, false, "Cash" ) ], true ), "desk", later );
	Check( add.Saved != null && await db.BookingPlayers.CountAsync( p => p.BookingId == classes[0].Id ) == 3 && await db.BookingPlayers.AnyAsync( p => p.BookingId == classes[0].Id && p.MemberId == guest.Id && p.RateCents == 2800 && p.PaidBy == PaymentMethod.Credit ) && await db.BookingPlayers.AnyAsync( p => p.Name == "Dropin Visitor" && p.RateCents == 1800 && p.PaidBy == PaymentMethod.Cash ), "Appending keeps existing payments/prices, and uses the common price when public price is blank." );
	var removed = await BookingSave.SaveAsync( db, new NoEmail(), site, edit with { Scope = "one", RepeatUntil = null, Players = [] }, "admin", later, true );
	Check( removed.Saved != null && !await db.BookingPlayers.AnyAsync( p => p.BookingId == classes[0].Id ), "Only Admin can remove past attendance." );
	Console.WriteLine( "PASS: drop-in roll call, per-visit prices, payment, privacy, series isolation and past-day permissions." );
}

static async Task DropInListingChecksAsync( string address, RtcDbContext db )
{
	db.ChangeTracker.Clear();
	var site = await db.Sites.SingleAsync( s => s.Id == 1 );
	SiteProgram Fixture( string name, string slug, ProgramGroup group, bool recordNames, bool hidden ) => new()
	{
		SiteId = site.Id, Name = name, Slug = slug, Group = group, Active = true, RecordDropInNames = recordNames, Hidden = hidden,
		PriceCents = recordNames ? 1500 : null, PriceUnit = recordNames ? "Visit" : null,
		Levels = [ new() { Key = "L1", Name = "Open" } ], Schedules = [ new() { Key = "S2", Name = "Winter" } ], NextKey = 3
	};
	var listed = Fixture( "Listed Drop In", "listed-drop-in", ProgramGroup.Adult, true, false );
	db.SitePrograms.AddRange(
		Fixture( "Little Hitters", "little-hitters", ProgramGroup.Junior, false, false ),
		Fixture( "Plain Clinic", "plain-clinic", ProgramGroup.Adult, false, false ),
		Fixture( "Quiet Clinic", "quiet-clinic", ProgramGroup.Adult, false, true ),
		listed,
		Fixture( "Hidden Drop In", "hidden-drop-in", ProgramGroup.Adult, true, true ) );
	db.Events.Add( new Event { Title = "Club Mixer", Slug = "club-mixer" } );
	await db.SaveChangesAsync();

	var groups = ( await BookingDialog.LoadAsync( db, site, new DateOnly( 2026, 12, 8 ), new DateTime( 2026, 12, 8, 12, 0, 0 ), true ) ).Programs;
	List<string> Picked( string label ) => [ .. groups.Single( g => g.Label == label ).Items.Select( i => i.Name ) ];
	var dropIns = Picked( "Drop In Programs" );
	var adults = Picked( "Adults & Seniors" );
	Check( groups.Select( g => g.Label ).SequenceEqual( [ "Juniors", "Adults & Seniors", "Drop In Programs", "Club Events" ] ), "The Class or Program picker lists Drop In Programs after Adults & Seniors and before Club Events." );
	Check( dropIns.Contains( "Listed Drop In" ) && dropIns.Contains( "Hidden Drop In" ) && !dropIns.Contains( "Plain Clinic" ) && !dropIns.Contains( "Quiet Clinic" ), "Drop In Programs holds every program that records drop in names, listed or hidden, and no other." );
	Check( adults.Contains( "Plain Clinic" ) && adults.Contains( "Quiet Clinic" ) && !adults.Contains( "Listed Drop In" ) && !adults.Contains( "Hidden Drop In" ), "A drop in program is offered only under Drop In Programs, and Hidden alone doesn't move a class out of its group." );

	using var visitor = new HttpClient( new HttpClientHandler { AllowAutoRedirect = false } ) { BaseAddress = new Uri( address ) };
	visitor.DefaultRequestHeaders.Add( "X-Verify-Role", "Anonymous" );
	using var admin = new HttpClient( new HttpClientHandler { AllowAutoRedirect = false, CookieContainer = new CookieContainer() } ) { BaseAddress = new Uri( address ) };
	var pages = new[] { "/indoor", "/courts/indoor", "/indoor/programs/plain-clinic" };

	async Task<string> BodyAsync( HttpClient client, string path )
	{
		using var response = await client.GetAsync( path );
		Check( response.IsSuccessStatusCode, $"GET {path}: {response.StatusCode}" );
		return await response.Content.ReadAsStringAsync();
	}

	async Task ListingAsync( bool shown, string when )
	{
		foreach ( var path in pages )
		{
			var html = await BodyAsync( visitor, path );
			Check( html.Contains( "/indoor/programs/listed-drop-in" ) == shown, $"{when}: {path} {( shown ? "lists" : "omits" )} Listed Drop In." );
			Check( !html.Contains( "/indoor/programs/hidden-drop-in" ) && !html.Contains( "/indoor/programs/quiet-clinic" ), $"{path} omits the programs set to Do Not List Class Publicly." );
		}
	}

	await ListingAsync( true, "Not hidden" );
	foreach ( var slug in new[] { "hidden-drop-in", "quiet-clinic" } ) await BodyAsync( visitor, $"/indoor/programs/{slug}" );
	foreach ( var (path, shown, omitted) in new[] { ( "/hidden-drop-in", "listed-drop-in", "hidden-drop-in" ), ( "/quiet-clinic", "plain-clinic", "quiet-clinic" ) } )
	{
		var lost = await Rtc.Web.Pages.Errors.PageNotFound.LoadAsync( db, new FixedTime(), path );
		Check( lost.Guesses.Any( g => g.Path.EndsWith( "/programs/" + shown ) ) && !lost.Guesses.Any( g => g.Path.EndsWith( "/programs/" + omitted ) ), $"The 404 page for {path} guesses listed programs only." );
	}

	var editor = $"/admin/indoor/programs/program/{listed.Id}";
	static bool Switched( string html ) => Regex.Matches( html, "<input[^>]*>" ).Select( m => m.Value ).Single( t => t.Contains( "name=\"Input.Hidden\"" ) && t.Contains( "type=\"checkbox\"" ) ).Contains( "checked" );
	async Task<HttpResponseMessage> SaveAsync( bool hide )
	{
		var token = Regex.Match( await BodyAsync( admin, editor ), "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"" );
		Check( token.Success, "Antiforgery token present on the Program editor." );
		return await admin.PostAsync( editor, new FormUrlEncodedContent( new Dictionary<string, string>
		{
			["__RequestVerificationToken"] = WebUtility.HtmlDecode( token.Groups[1].Value ),
			["Input.Name"] = "Listed Drop In", ["Input.Price"] = "15.00", ["Input.PriceUnit"] = "Visit", ["Input.Membership"] = nameof( ProgramMembership.NotRequired ),
			["Input.RecordDropInNames"] = "true", ["Input.Hidden"] = hide ? "true" : "false"
		} ) );
	}
	async Task<bool> SavedHiddenAsync() => ( await db.SitePrograms.AsNoTracking().SingleAsync( p => p.Id == listed.Id ) ).Hidden;

	var form = await BodyAsync( admin, editor );
	Check( form.Contains( "Record Drop In Names" ) && form.Contains( "Do Not List Class Publicly" ) && !form.Contains( "Track attendance" ) && !Switched( form ), "The Program editor offers Record Drop In Names and Do Not List Class Publicly, off for a listed class." );
	var hide = await SaveAsync( true );
	Check( hide.StatusCode == HttpStatusCode.Redirect && await SavedHiddenAsync(), $"Saving the Program editor with Do Not List Class Publicly on: {hide.StatusCode}." );
	await ListingAsync( false, "Hidden in the editor" );
	Check( Switched( await BodyAsync( admin, editor ) ), "The Program editor shows Do Not List Class Publicly on after it is saved." );
	var show = await SaveAsync( false );
	Check( show.StatusCode == HttpStatusCode.Redirect && !await SavedHiddenAsync(), $"Saving the Program editor with Do Not List Class Publicly off: {show.StatusCode}." );
	await ListingAsync( true, "Listed again in the editor" );
	Console.WriteLine( "PASS: Drop In Programs picker group, and Do Not List Class Publicly in the editor, menu, site and program pages, 404 guesses, with direct URLs still open." );
}

static async Task TypedGuestChecksAsync( RtcDbContext db )
{
	var site = await db.Sites.SingleAsync( s => s.Id == 1 );
	var rate = await db.CourtRates.SingleAsync( r => r.SiteId == 1 );
	var now = new DateTime( 2026, 12, 1, 12, 0, 0 );
	var input = new BookingSave.Input( "2026-12-01", 900, 960, null, [ new( 900, [ 1 ] ) ], [ new( null, "Typed Guest", rate.Id, null, false, null ) ], false, null, null, null, null, null, false );
	var confirmation = await BookingSave.SaveAsync( db, new NoEmail(), site, input, "verify@example.test", now, true );
	Check( confirmation.Saved is null && !await db.Members.AnyAsync( m => m.FirstName == "Typed" ), "Declining a typed-guest confirmation creates neither a person nor memberships." );
	var failed = await BookingSave.SaveAsync( db, new NoEmail(), site, input with { Confirmed = true, Start = 780, End = 840, Segments = [ new( 780, [ 1 ] ) ] }, "verify@example.test", now, true );
	Check( failed.Problem is not null && !await db.Members.AnyAsync( m => m.FirstName == "Typed" ), "A conflicting booking cannot leave a typed guest behind." );
	var saved = await BookingSave.SaveAsync( db, new NoEmail(), site, input with { Confirmed = true }, "verify@example.test", now, true );
	Check( saved.Saved is not null, "Typed guest booking saves: " + saved.Problem?.Message );
	var guest = await db.Members.Include( m => m.Memberships ).SingleAsync( m => m.FirstName == "Typed" );
	Check( guest.Memberships.Count == 0, "A typed guest is saved without site memberships." );
	var reused = await BookingSave.SaveAsync( db, new NoEmail(), site, input with { Confirmed = true, Start = 1020, End = 1080, Segments = [ new( 1020, [ 1 ] ) ] }, "verify@example.test", now, true );
	Check( reused.Saved is not null && await db.Members.CountAsync( m => m.FirstName == "Typed" ) == 1
		&& !await db.Memberships.AnyAsync( m => m.MemberId == guest.Id ), "Reusing a typed guest neither duplicates the person nor creates memberships." );
	Console.WriteLine( "PASS: typed guests are created only with successful bookings and have no memberships." );
}

static async Task DraftChecksAsync( IServiceProvider services )
{
	var drafts = services.GetRequiredService<BrochureDrafts>();
	await drafts.CreateAsync( "indoor" );
	await using ( var draft = drafts.OpenDraft( "indoor" ) )
	{
		( await draft.MembershipDues.SingleAsync( d => d.Id == 2 ) ).CoversHousehold = false;
		await draft.SaveChangesAsync();
		using var scope = services.CreateScope();
		var live = scope.ServiceProvider.GetRequiredService<RtcDbContext>();
		var membership = await live.Memberships.SingleAsync( m => m.MemberId == 103 && m.SiteId == 1 );
		membership.IsPrimary = true;
		await live.SaveChangesAsync();
		try
		{
			var page = new Rtc.Web.Pages.Admin.Membership.IndexModel( draft )
			{
				PageContext = new() { HttpContext = new DefaultHttpContext() }
			};
			page.HttpContext.Request.RouteValues["site"] = "indoor";
			await page.OnGetAsync();
			var family = page.Dues.Single( d => d.Id == 2 );
			Check( family.MemberCount == 2 && family.NeedsPrimaryCount == 0, "Draft dues use current live memberships and household rules, not the draft's stale membership snapshot." );
		}
		finally
		{
			membership.IsPrimary = false;
			await live.SaveChangesAsync();
		}
	}
	var refused = false;
	try { await drafts.ApplyAsync( "indoor" ); }
	catch ( InvalidOperationException error ) when ( error.Message.Contains( "still has members" ) ) { refused = true; }
	Check( refused, "A draft cannot remove live household coverage." );
	using ( var scope = services.CreateScope() )
	{
		var db = scope.ServiceProvider.GetRequiredService<RtcDbContext>();
		Check( ( await db.MembershipDues.SingleAsync( d => d.Id == 2 ) ).CoversHousehold, "Refused draft leaves live coverage intact." );
	}
	drafts.Discard( "indoor" );
	Console.WriteLine( "PASS: draft apply preserves live households." );
}

static async Task HttpChecksAsync( string address, IServiceProvider services )
{
	using var client = new HttpClient( new HttpClientHandler { AllowAutoRedirect = false, CookieContainer = new CookieContainer() } ) { BaseAddress = new Uri( address ) };
	var members = "/admin/club/members";
	var audit = "/admin/club/reports/guest-audit";
	var auditReturn = audit + "?view=30&q=Person&p=2";
	static string? ReturnOf( string href ) => Regex.Match( WebUtility.HtmlDecode( href ), "[?&]returnUrl=([^&]*)" ) is { Success: true } found ? Uri.UnescapeDataString( found.Groups[1].Value ) : null;
	static List<string?> ReturnsOf( string html, string page ) => [ .. Regex.Matches( html, $"href=\"([^\"]*/members/{page}/\\d+\\?[^\"]*)\"" ).Select( match => ReturnOf( match.Groups[1].Value ) ) ];
	foreach ( var view in new[] { "all", "guests" } )
	{
		var list = await client.GetStringAsync( members + "?view=" + view );
		Check( !list.Contains( "/members/merge/" ) && !list.Contains( ">Actions</span>" ),
			"Members hides Merge until the presentation toggle is on, with no Actions column." );
		Check( Regex.Matches( list, "class=\"admin-row-link\"" ).Count == 25, "Each Members row has one link that opens the person on row click." );
	}
	var simpleEditor = await client.GetStringAsync( members + "/member/100" );
	Check( Regex.Matches( simpleEditor, "data-simple-member" ).Count == 2 && !simpleEditor.Contains( "data-membership-primary" )
		&& !simpleEditor.Contains( "data-household-table" ), "Simple mode is the default and hides full membership controls and households." );
	var simpleCsv = await client.GetStringAsync( members + "?handler=Csv&view=members" );
	Check( !simpleCsv.Contains( "Primary Member" ) && !simpleCsv.Contains( "\"Family\"" ) && simpleCsv.Contains( "\"Member\"" ),
		"Simple CSV contains member/guest status rather than types and household information." );
	Check( !( await client.GetStringAsync( "/admin/indoor/membership" ) ).Contains( "data-label=\"Members\"" ),
		"Simple mode hides membership counts and warnings." );
	var publicPage = await client.GetStringAsync( "/courts/indoor" );
	Check( publicPage.Contains( ">Presentation</div>" ) && publicPage.Contains( "User Merge Support" ) && publicPage.Contains( "Full Membership" ),
		"The Admin user sees Presentation in the public menu." );
	var prefixedPage = await client.GetStringAsync( "/rtc/courts/indoor" );
	Check( prefixedPage.Contains( "action=\"/rtc/admin/presentation\"" )
		&& prefixedPage.Contains( "href=\"/rtc/prototype/court-display.html\"" ),
		"Presentation forms and links respect the application's path base." );
	foreach ( var prototype in new[] { "court-display.html", "booking-email.html", "events-past-layouts.html", "whats-new-flyers.html" } )
	{
		Check( Regex.IsMatch( publicPage, $"href=\"/prototype/{Regex.Escape( prototype )}[^\"]*\" target=\"_blank\" rel=\"noopener\"" ),
			"Presentation opens the approved prototype in a new tab: " + prototype );
		Check( ( await client.GetAsync( "/prototype/" + prototype ) ).IsSuccessStatusCode, "Published prototype is available: " + prototype );
	}
	var enabledMerge = await PostAsync( "/admin/presentation", new() { ["feature"] = "merge", ["enabled"] = "true", ["returnUrl"] = members + "?view=guests" } );
	Check( enabledMerge.StatusCode == HttpStatusCode.Redirect && enabledMerge.Headers.Location?.OriginalString == members + "?view=guests"
		&& enabledMerge.Headers.GetValues( "Set-Cookie" ).Any( value => value.Contains( PresentationSettings.MergeCookie ) && value.Contains( "httponly", StringComparison.OrdinalIgnoreCase ) ),
		"Presentation writes a cookie and returns to the current view." );
	var guestsOn = await client.GetStringAsync( members + "?view=guests" );
	Check( guestsOn.Contains( "/members/merge/" ), "Merge presentation toggle restores the guest action." );
	Check( Regex.Matches( guestsOn, "/members/merge/\\d+(?:\\?[^\"]*)?\"" ).Count == 25 && !( await client.GetStringAsync( members + "?view=members" ) ).Contains( "/members/merge/" ),
		"Merge with Existing shows once per guest row and never for a member." );
	var guestMergeReturns = ReturnsOf( guestsOn, "merge" );
	Check( guestMergeReturns.Count == 25 && guestMergeReturns.All( url => url == members + "?view=guests&sort=name&dir=asc" ),
		"Members Merge links return to the list's view, filter, page and sort." );
	var auditOn = await client.GetStringAsync( audit ) + await client.GetStringAsync( audit + "?p=2" );
	var auditMergeIds = Regex.Matches( auditOn, "/admin/club/members/merge/(\\d+)(?:\\?[^\"]*)?\"" ).Select( match => int.Parse( match.Groups[1].Value, CultureInfo.InvariantCulture ) ).ToList();
	Check( auditMergeIds.Count == 30 && !auditMergeIds.Contains( 102 ) && auditOn.Contains( "/admin/club/members/member/102?returnUrl=" ),
		"Guest Audit offers Merge with Existing only to people who are still guests, and always offers Manage." );
	foreach ( var auditPageUrl in new[] { audit + "?view=7&p=2", auditReturn } )
	{
		var auditPage = await client.GetStringAsync( auditPageUrl );
		var auditRows = Regex.Matches( auditPage, "class=\"admin-row-link\"" ).Count;
		var manageReturns = ReturnsOf( auditPage, "member" );
		var mergeReturns = ReturnsOf( auditPage, "merge" );
		Check( auditRows > 0 && manageReturns.Count == auditRows * 2 && mergeReturns.Count == auditRows && manageReturns.Concat( mergeReturns ).All( url => url == auditPageUrl ),
			"Guest Audit Manage and Merge links return to the view, filter and page they came from: " + auditPageUrl );
	}
	await PostAsync( "/admin/presentation", new() { ["feature"] = "merge", ["enabled"] = "false", ["returnUrl"] = members } );
	await PostAsync( "/admin/presentation", new() { ["feature"] = "membership", ["enabled"] = "true", ["returnUrl"] = members } );
	Check( ( await PostAsync( "/admin/presentation", new() { ["feature"] = "unknown", ["enabled"] = "true", ["returnUrl"] = members } ) ).StatusCode == HttpStatusCode.BadRequest
		&& ( await PostAsync( "/admin/presentation", new() { ["feature"] = "membership", ["enabled"] = "true", ["returnUrl"] = "https://example.test/" } ) ).StatusCode == HttpStatusCode.BadRequest,
		"Presentation rejects unknown settings and external return URLs." );
	foreach ( var path in new[] { members, members + "/member", members + "/member/100", members + "/merge/1", audit, audit + "?view=30", "/admin/club/reports", "/admin/club" } )
	{
		using var response = await client.GetAsync( path );
		Check( response.IsSuccessStatusCode, $"GET {path}: {response.StatusCode} {await response.Content.ReadAsStringAsync()}" );
	}
	var indoorDues = await client.GetStringAsync( "/admin/indoor/membership" );
	var outdoorDues = await client.GetStringAsync( "/admin/outdoor/membership" );
	static string DueRow( string html, int id ) => Regex.Match( html, $"<tr data-id=\"{id}\"[^>]*>[\\s\\S]*?</tr>" ).Value;
	static bool MemberCount( string row, int count ) => Regex.IsMatch( row, $"data-label=\"Members\"[^>]*>\\s*<span>{count}</span>" );
	Check( MemberCount( DueRow( indoorDues, 1 ), 0 ) && MemberCount( DueRow( indoorDues, 2 ), 1 ),
		"Dues show zero for unused types and count only the primary for household types." );
	Check( DueRow( indoorDues, 2 ).Contains( ">1 needs primary</span>" )
		&& !indoorDues.Contains( "Unassigned Household" ) && !indoorDues.Contains( "/members/member/" ),
		"Unassigned households show a separate warning count, without names or member links." );
	Check( MemberCount( DueRow( outdoorDues, 3 ), 1 ) && MemberCount( DueRow( outdoorDues, 4 ), 1 )
		&& !outdoorDues.Contains( "needs primary" ) && !outdoorDues.Contains( "need primary" ),
		"Dues counts stay site-specific, include individual No Charge members and do not warn for designated primaries." );
	var page1 = await client.GetStringAsync( audit );
	var page2 = await client.GetStringAsync( audit + "?p=2" );
	Check( Regex.Matches( page1, "<tr>" ).Count == 26 && Regex.Matches( page2, "<tr>" ).Count == 7, "Rendered pages contain 25 then 6 people." );
	Check( Regex.Matches( page1, "class=\"admin-row-link\"" ).Count == 25 && Regex.Matches( page2, "class=\"admin-row-link\"" ).Count == 6
		&& !page1.Contains( "/members/merge/" ) && !page2.Contains( "/members/merge/" ),
		"Guest Audit rows open their person on click and hide Merge until the presentation toggle is on." );
	Check( ( await client.GetStringAsync( "/admin/club/reports" ) ).Contains( "class=\"admin-row-link\"" ), "Reports rows open their report on click." );
	var bookings = "/rtc/admin/club/reports/bookings";
	Check( ( await client.GetStringAsync( bookings ) ).Contains( "Download CSV" ), "Bookings offers the CSV download." );
	foreach ( var (period, dates) in new[] { ("day", "2026-11-27-2026-11-27"), ("week", "2026-11-30-2026-12-06"),
		("last-week", "2026-11-23-2026-11-29"), ("month", "2026-12-01-2026-12-31"), ("last-month", "2026-11-01-2026-11-30") } )
	{
		using var file = await client.GetAsync( $"{bookings}?handler=Csv&location=indoor&period={period}&date=2026-11-27" );
		Check( file.IsSuccessStatusCode && file.Content.Headers.ContentDisposition?.FileName?.Trim( '"' ) == $"bookings-indoor-{dates}.csv", $"Bookings exports the {period} period in club time." );
		var bookingCsv = await file.Content.ReadAsStringAsync();
		Check( !bookingCsv.Contains( "Outdoor Site" ) && ( period != "day" || bookingCsv.Contains( "Cancelled by closure" ) ), "Bookings filters by site and marks closed-time bookings." );
	}
	var csv = await client.GetStringAsync( audit + "?handler=Csv" );
	Check( csv.Split( '\n', StringSplitOptions.RemoveEmptyEntries ).Length == 32, "CSV includes every row, not just 25." );
	Check( csv.Contains( "\"'=Formula,\"\"Name\"\"\"" ), "CSV quotes and neutralizes spreadsheet formulas." );
	Check( ( await client.GetStringAsync( audit + "?handler=Csv&q=guest3@example.test" ) ).Split( '\n', StringSplitOptions.RemoveEmptyEntries ).Length == 2, "CSV uses the same filter." );
	Check( ( await client.GetAsync( audit + "?view=bad" ) ).StatusCode == HttpStatusCode.BadRequest, "Invalid view rejected." );
	var pastEnd = await client.GetAsync( audit + "?p=999" );
	var pastEndFiltered = await client.GetAsync( audit + "?q=guest3@example.test&p=999" );
	Check( pastEnd.StatusCode == HttpStatusCode.Redirect && pastEnd.Headers.Location?.OriginalString == audit + "?view=7&p=2"
		&& pastEndFiltered.StatusCode == HttpStatusCode.Redirect && pastEndFiltered.Headers.Location?.OriginalString == audit + "?view=7&q=guest3@example.test",
		"An out-of-range Guest Audit page falls back to the last valid page while preserving view and filter." );
	Check( ( await client.GetAsync( audit + "?p=abc" ) ).StatusCode == HttpStatusCode.BadRequest, "Invalid page rejected." );
	var activity = members + "/member/100/Activity";
	var activityFirst = await client.GetStringAsync( activity + "/1" );
	var activitySecond = await client.GetStringAsync( activity + "/2" );
	static int[] ActivityIds( string html ) => [ .. Regex.Matches( html, "data-booking-id=\"(\\d+)\"" ).Select( match => int.Parse( match.Groups[1].Value, CultureInfo.InvariantCulture ) ) ];
	Check( ActivityIds( activityFirst ).Length == 25 && ActivityIds( activitySecond ).Length == 3, "Activity pages contain 25 then 3 bookings, without inferred PCT attendance." );
	Check( activityFirst.Contains( "Coach Example" ) && activityFirst.Contains( "With Dependent Member" ) && !activityFirst.Contains( "With Primary Member" ), "Activity shows the pro and other players, not the member themself." );
	Check( activityFirst.Contains( "Indoor Courts 1, 2" ) && activityFirst.Contains( "Outdoor Court 3" ) && activityFirst.Contains( ">90 min</td>" ) && !activityFirst.Contains( ">180 min</td>" ), "Activity distinguishes sites and does not multiply duration by concurrent courts." );
	Check( activityFirst.Contains( ">Upcoming</span>" ) && !activityFirst.Contains( ">Cancelled</span>" ) && activityFirst.Contains( ">Moved Inside</span>" ), "Activity includes future and moved bookings with status chips." );
	Check( !activitySecond.Contains( ">Upcoming</span>" ) && !activityFirst.Contains( "<form" ) && !activityFirst.Contains( "?activityPage=" ), "Activity is a read-only fragment with query-free paging." );
	foreach ( var (path, status) in new[]
	{
		( activity + "/0", HttpStatusCode.BadRequest ), ( activity + "/999", HttpStatusCode.NotFound ),
		( activity + "/2147483647", HttpStatusCode.NotFound ), ( activity + "/abc", HttpStatusCode.NotFound ),
		( members + "/member/999999/Activity/1", HttpStatusCode.NotFound ),
		( "/admin/indoor/members/member/100/Activity/1", HttpStatusCode.NotFound )
	} )
	{
		Check( ( await client.GetAsync( path ) ).StatusCode == status, "Invalid activity request: " + path );
	}
	var editor = await client.GetStringAsync( members + "/member/100" );
	Check( editor.Contains( "data-member-activity=" ) && !Regex.IsMatch( editor, "<form\\b[\\s\\S]*?data-member-activity=[\\s\\S]*?</form>" ), "Activity sits outside the member form." );
	var primaryTag = ( string html, int index ) => Regex.Match( html, $"<select[^>]*name=\"Input\\.Memberships\\[{index}\\]\\.PrimaryMemberId\"[^>]*>" ).Value;
	Check( editor.Contains( ">Household</h3>" ) && Regex.IsMatch( editor, "<a href=\"/admin/club/members/member/101\">Dependent Member</a>" )
		&& editor.Contains( "dependent@example.test" ) && editor.Contains( "555-0123" ) && editor.Contains( "Nov 26, 2026" ), "Household table shows contact and last valid visit, excluding future, moved and closed bookings." );
	Check( editor.Contains( ">Indoor Membership</h2>" ) && editor.Contains( ">Outdoor Membership</h2>" ) && editor.Contains( "Non-Member / Guest" )
		&& !editor.Contains( "name=\"Input.Active\"" ) && !editor.Contains( "name=\"Input.IsGuest\"" ) && !editor.Contains( "name=\"Input.NoCharge\"" ), "Editor has site-specific sections instead of global membership flags." );
	Check( !primaryTag( editor, 0 ).Contains( "disabled" ) && Regex.IsMatch( editor, "<option value=\"0\" selected=\"selected\">This Person Is the Primary</option>" ), "A flagged primary is an enabled explicit choice, not an empty placeholder." );
	Check( primaryTag( editor, 1 ).Contains( "disabled" ) && Regex.IsMatch( editor, "<option value=\"\" data-primary-text=\"[^\"]*\" data-none-text=\"[^\"]*\"( selected=\"selected\")?>Household Memberships Only</option>" ), "Primary Member is disabled and shown as a placeholder without a household membership." );
	Check( Regex.IsMatch( editor, "<a class=\"small ms-2\" hidden=\"hidden\" data-primary-view>" ), "No View link shows when this person is the primary." );
	var dependentEditor = await client.GetStringAsync( members + "/member/101" );
	Check( !primaryTag( dependentEditor, 0 ).Contains( "disabled" ) && !dependentEditor.Contains( "data-household-locked=\"true\"" )
		&& Regex.IsMatch( dependentEditor, "<a href=\"/admin/club/members/member/100\" class=\"small ms-2\" data-primary-view>View" )
		&& !dependentEditor.Contains( "data-household-table" ), "A household member can change their primary and has a View link to them." );
	Check( !( await client.GetStringAsync( members + "/member" ) ).Contains( "data-member-activity=" ), "Unsaved new members have no activity." );
	var householdList = await client.GetStringAsync( members + "?view=members" );
	Check( Regex.Matches( householdList, ">P</span>" ).Count == 2, "Only the two flagged site memberships get P badges, not unassigned households, dependents or individuals." );
	static string PrimaryOptions( string html, int site ) => Regex.Match( html, $"<select[^>]*name=\"Input\\.Memberships\\[{site}\\]\\.PrimaryMemberId\"[^>]*>([\\s\\S]*?)</select>" ).Groups[1].Value;
	Check( !PrimaryOptions( dependentEditor, 0 ).Contains( "value=\"103\"" ) && PrimaryOptions( dependentEditor, 1 ).Contains( "value=\"103\"" ), "Explicit primary designation applies only at its site; a null Indoor link alone is not enough." );
	using ( var scope = services.CreateScope() )
	{
		var db = scope.ServiceProvider.GetRequiredService<RtcDbContext>();
		var activityOrder = await db.Bookings.Where( b => b.Players.Any( p => p.MemberId == 100 ) )
			.OrderByDescending( b => b.Date ).ThenByDescending( b => b.Start ).ThenByDescending( b => b.Id ).Select( b => b.Id ).ToListAsync();
		Check( ActivityIds( activityFirst ).Concat( ActivityIds( activitySecond ) ).SequenceEqual( activityOrder ), "Activity is newest first across page boundaries with stable date, time and ID ordering." );
		var people = await db.Members.Include( m => m.Memberships ).ThenInclude( m => m.MembershipDue ).ToListAsync();
		foreach ( var column in new[] { "name", "contact", "indoor", "outdoor" } )
		{
			Func<Member, string?> key = column switch
			{
				"contact" => m => m.Email,
				"indoor" => m => m.Memberships.SingleOrDefault( s => s.SiteId == 1 )?.MembershipDue.Label ?? "Guest",
				"outdoor" => m => m.Memberships.SingleOrDefault( s => s.SiteId == 2 )?.MembershipDue.Label ?? "Guest",
				_ => m => m.LastName
			};
			foreach ( var direction in new[] { "asc", "desc" } )
			{
				var sorted = direction == "desc" ? people.OrderByDescending( key, StringComparer.OrdinalIgnoreCase ) : people.OrderBy( key, StringComparer.OrdinalIgnoreCase );
				var expected = column == "name" && direction == "desc"
					? sorted.ThenByDescending( m => m.FirstName, StringComparer.OrdinalIgnoreCase ).ThenBy( m => m.Id )
					: sorted.ThenBy( m => m.LastName, StringComparer.OrdinalIgnoreCase ).ThenBy( m => m.FirstName, StringComparer.OrdinalIgnoreCase ).ThenBy( m => m.Id );
				var first = await client.GetStringAsync( $"{members}?sort={column}&dir={direction}" );
				var second = await client.GetStringAsync( $"{members}?sort={column}&dir={direction}&p=2" );
				Check( MemberIds( first ).Concat( MemberIds( second ) ).SequenceEqual( expected.Select( m => m.Id ) ), $"{column} {direction} sorts across both pages." );
				Check( first.Contains( $"name=\"sort\" value=\"{column}\"" ) && first.Contains( $"name=\"dir\" value=\"{direction}\"" ), "Search preserves sorting." );
			}
		}
	}
	Check( ( await client.GetAsync( members + "?sort=invalid" ) ).StatusCode == HttpStatusCode.BadRequest, "Invalid sort column rejected." );
	Check( ( await client.GetAsync( members + "?view=inactive" ) ).StatusCode == HttpStatusCode.BadRequest, "The removed Active flag has no remaining list view." );
	var memberCsv = await client.GetStringAsync( members + "?handler=Csv&view=guests&q=no-match&p=2" );
	Check( memberCsv.Split( '\n', StringSplitOptions.RemoveEmptyEntries ).Length == 33, "Members CSV exports the whole selected view, ignoring search and paging." );
	Check( memberCsv.Contains( "\"'=Formula,\"\"Name\"\"\"" ), "Member CSV uses spreadsheet-safe escaping." );
	Check( memberCsv.Contains( "Indoor No Charge" ) && memberCsv.Contains( "Outdoor No Charge" ) && !memberCsv.Contains( ",Active," ), "CSV describes per-site flags rather than global state." );
	Check( MemberIds( await client.GetStringAsync( members + "?view=members&q=Outdoor" ) ).Contains( 102 )
		&& !MemberIds( await client.GetStringAsync( members + "?view=guests&q=Outdoor" ) ).Contains( 102 ), "A member of either site belongs to Members, not the Guests-only view." );
	Check( ( await client.GetStringAsync( members + "?handler=Csv&view=members" ) ).Split( '\n', StringSplitOptions.RemoveEmptyEntries ).Length == 5, "Members-only CSV excludes guests." );
	foreach ( var role in new[] { "Bookings", "Content", "Anonymous" } )
	{
		client.DefaultRequestHeaders.Remove( "X-Verify-Role" );
		client.DefaultRequestHeaders.Add( "X-Verify-Role", role );
		Check( !( await client.GetAsync( audit ) ).IsSuccessStatusCode && !( await client.GetAsync( audit + "?handler=Csv" ) ).IsSuccessStatusCode, role + " cannot open reports or CSV." );
		Check( !( await client.GetAsync( bookings + "?handler=Csv&location=indoor&period=week" ) ).IsSuccessStatusCode, role + " cannot download booking details." );
		Check( ( await client.GetAsync( members ) ).IsSuccessStatusCode == ( role == "Bookings" ), role + " member policy." );
		Check( ( await client.GetAsync( members + "?handler=Csv" ) ).IsSuccessStatusCode == ( role == "Bookings" ), role + " member CSV policy." );
		Check( ( await client.GetAsync( activity + "/1" ) ).IsSuccessStatusCode == ( role == "Bookings" ), role + " member activity policy." );
		Check( !( await client.PostAsync( "/admin/presentation", new FormUrlEncodedContent( new Dictionary<string, string>
		{
			["feature"] = "membership", ["enabled"] = "true", ["returnUrl"] = members
		} ) ) ).IsSuccessStatusCode, role + " cannot change presentation settings." );
		var rolePage = await client.GetStringAsync( "/courts/indoor" );
		Check( !rolePage.Contains( ">Presentation</div>" ), role + " cannot see presentation controls." );
		if ( role == "Bookings" )
		{
			Check( ( await client.GetStringAsync( members + "/member/100" ) ).Contains( "data-simple-member" ),
				"An Admin's presentation cookie does not enable full membership for another role." );
		}
	}
	client.DefaultRequestHeaders.Remove( "X-Verify-Role" );
	var unassignedFields = Fields( "Unassigned", "Household", 2 );
	unassignedFields["Input.Memberships[1].DueId"] = "4";
	unassignedFields["Input.Memberships[1].PrimaryMemberId"] = "0";
	var blankPrimary = await PostAsync( members + "/member/103", unassignedFields );
	Check( blankPrimary.StatusCode == HttpStatusCode.OK && ( await blankPrimary.Content.ReadAsStringAsync() ).Contains( "choose This Person Is the Primary" ), "A blank household choice does not implicitly designate a primary." );
	foreach ( var id in new[] { "103", "101", "-1" } )
	{
		var invalidPrimary = Fields( "Dependent", "Member", 2 );
		invalidPrimary["Input.Memberships[0].PrimaryMemberId"] = id;
		var response = await PostAsync( members + "/member/101", invalidPrimary );
		Check( response.StatusCode == HttpStatusCode.OK && ( await response.Content.ReadAsStringAsync() ).Contains( "Choose a primary" ), "Forged unflagged, self-linked or invalid primary is rejected: " + id );
	}
	unassignedFields["Input.Memberships[0].PrimaryMemberId"] = "0";
	Check( ( await PostAsync( members + "/member/103", unassignedFields ) ).StatusCode == HttpStatusCode.Redirect, "Explicit self-primary choice saves." );
	using ( var scope = services.CreateScope() )
	{
		var db = scope.ServiceProvider.GetRequiredService<RtcDbContext>();
		var designated = await db.Memberships.SingleAsync( m => m.MemberId == 103 && m.SiteId == 1 );
		Check( designated.IsPrimary && designated.PrimaryMemberId is null, "Self-primary persists a separate per-site flag, not a self-referencing foreign key." );
	}
	Check( PrimaryOptions( await client.GetStringAsync( members + "/member/101" ), 0 ).Contains( "value=\"103\"" ), "A newly designated primary becomes selectable." );
	var reparent = Fields( "Primary", "Member", 2 );
	reparent["Input.Memberships[0].PrimaryMemberId"] = "103";
	var reparentResponse = await PostAsync( members + "/member/100", reparent );
	Check( reparentResponse.StatusCode == HttpStatusCode.OK && ( await reparentResponse.Content.ReadAsStringAsync() ).Contains( "Save and Remove Primary Links" ), "Changing a primary with dependents requires confirmation." );
	unassignedFields["Input.Memberships[0].PrimaryMemberId"] = "100";
	Check( ( await PostAsync( members + "/member/103", unassignedFields ) ).StatusCode == HttpStatusCode.Redirect, "A primary without dependents can join another household." );
	using ( var scope = services.CreateScope() )
	{
		var db = scope.ServiceProvider.GetRequiredService<RtcDbContext>();
		var memberships = await db.Memberships.Where( m => m.MemberId == 103 ).ToListAsync();
		Check( !memberships.Single( m => m.SiteId == 1 ).IsPrimary && memberships.Single( m => m.SiteId == 1 ).PrimaryMemberId == 100
			&& memberships.Single( m => m.SiteId == 2 ).IsPrimary, "Linking another primary clears only that site's designation." );
	}
	Check( !PrimaryOptions( await client.GetStringAsync( members + "/member/101" ), 0 ).Contains( "value=\"103\"" ), "A dependent is never offered as a primary." );
	var chain = Fields( "Dependent", "Member", 2 );
	chain["Input.Memberships[0].PrimaryMemberId"] = "103";
	var chainResponse = await PostAsync( members + "/member/101", chain );
	Check( chainResponse.StatusCode == HttpStatusCode.OK && ( await chainResponse.Content.ReadAsStringAsync() ).Contains( "Choose a primary" ), "Forging a dependent as primary cannot create a chain." );
	var individualPrimary = Fields( "Outdoor", "Only", 1 );
	individualPrimary["Input.Memberships[0].PrimaryMemberId"] = "0";
	var individualResponse = await PostAsync( members + "/member/102", individualPrimary );
	Check( individualResponse.StatusCode == HttpStatusCode.OK && ( await individualResponse.Content.ReadAsStringAsync() ).Contains( "Choose a household membership" ), "An individual due cannot be flagged primary." );
	var guestFields = Fields( "New", "Guest", 1 );
	guestFields[ "Input.Memberships[0].DueId" ] = "";
	guestFields[ "Input.Memberships[0].NoCharge" ] = "true";
	Check( ( await PostAsync( members + "/member", guestFields ) ).StatusCode == HttpStatusCode.Redirect, "Guest with a posted No Charge flag saves." );
	using ( var scope = services.CreateScope() )
	{
		var db = scope.ServiceProvider.GetRequiredService<RtcDbContext>();
		var guest = await db.Members.Include( m => m.Memberships ).SingleAsync( m => m.FirstName == "New" && m.LastName == "Guest" );
		Check( guest.Memberships.Count == 0, "Saving a guest creates no memberships, even when No Charge is posted as true." );
		guestFields["Input.Memberships[0].DueId"] = "1";
		Check( ( await PostAsync( $"{members}/member/{guest.Id}", guestFields ) ).StatusCode == HttpStatusCode.Redirect, "A guest can become a member at one site." );
		var added = await db.Memberships.SingleAsync( m => m.MemberId == guest.Id );
		Check( added.SiteId == 1 && added.MembershipDueId == 1 && added.NoCharge, "Only the selected site's membership is created, with its No Charge setting." );
	}
	var forged = Fields( "New", "Person", 3 );
	Check( ( await PostAsync( members + "/member", forged ) ).StatusCode == HttpStatusCode.OK, "Wrong-site due fails validation." );
	var newPerson = Fields( "New", "Person", 1 );
	newPerson[ "Input.Memberships[0].NoCharge" ] = "true";
	newPerson[ "Input.Memberships[1].DueId" ] = "3";
	var created = await PostAsync( members + "/member", newPerson );
	Check( created.StatusCode == HttpStatusCode.Redirect, "Member save redirects after success." );
	using ( var scope = services.CreateScope() )
	{
		var db = scope.ServiceProvider.GetRequiredService<RtcDbContext>();
		var person = await db.Members.Include( m => m.Memberships ).SingleAsync( m => m.FirstName == "New" && m.LastName == "Person" );
		Check( person.Memberships.Count == 2 && person.Memberships.Single( m => m.SiteId == 1 ).MembershipDueId == 1
			&& person.Memberships.Single( m => m.SiteId == 2 ).MembershipDueId == 3, "Selecting both site memberships creates both rows in the same save." );
		Check( person.Memberships.Single( m => m.SiteId == 1 ).NoCharge && !person.Memberships.Single( m => m.SiteId == 2 ).NoCharge, "No Charge can differ even when both sites have a membership type." );
		var emptyActivity = await client.GetStringAsync( $"{members}/member/{person.Id}/Activity/1" );
		Check( emptyActivity.Contains( "No bookings for this person." ) && !emptyActivity.Contains( "0 bookings" ) && !emptyActivity.Contains( "Page 1 of 1" ),
			"Empty Activity shows only the empty-state message, not a redundant count or page summary." );
	}
	using ( var scope = services.CreateScope() )
	{
		var db = scope.ServiceProvider.GetRequiredService<RtcDbContext>();
		db.Members.Add( new Member { FirstName = "Earlier", LastName = "Duplicate", MergedIntoMemberId = 1 } );
		db.PctGroups.Add( new PctGroup { SiteId = 1, Name = "Archived merge fixture", IsDeleted = true, Members = [ new() { MemberId = 1 }, new() { MemberId = 100 } ] } );
		await db.SaveChangesAsync();
	}
	var mergeReturnPage = await client.GetStringAsync( members + "/merge/1?returnUrl=" + Uri.EscapeDataString( auditReturn ) );
	var encodedAuditReturn = WebUtility.HtmlEncode( auditReturn );
	Check( mergeReturnPage.Contains( $"href=\"{encodedAuditReturn}\" class=\"btn btn-secondary\"" )
		&& Regex.IsMatch( mergeReturnPage, "name=\"ReturnUrl\"[^>]*value=\"" + Regex.Escape( encodedAuditReturn ) + "\"" ),
		"Merge Cancel and the posted form preserve the Guest Audit URL." );
	foreach ( var invalidUrl in new[] { "https://example.test/away", "//example.test/away", members + "/member/100", "/admin/club/reports", audit + "/other", audit + "-other?view=all" } )
	{
		var refusedPage = await client.GetStringAsync( members + "/merge/1?returnUrl=" + Uri.EscapeDataString( invalidUrl ) );
		Check( refusedPage.Contains( $"href=\"{members}\" class=\"btn btn-secondary\"" ), "Merge Cancel refuses off-site, other-page and lookalike return URLs: " + invalidUrl );
	}
	var merged = await PostAsync( members + "/merge/1", new() { ["MemberId"] = "100" } );
	Check( merged.StatusCode == HttpStatusCode.Redirect && merged.Headers.Location?.OriginalString == members, "Guest merge succeeds and returns to the Members list by default." );
	var mergedFromAudit = await PostAsync( members + "/merge/31", new() { ["MemberId"] = "100", ["ReturnUrl"] = auditReturn } );
	Check( mergedFromAudit.StatusCode == HttpStatusCode.Redirect && mergedFromAudit.Headers.Location?.OriginalString == auditReturn,
		"A merge started from Guest Audit returns to that page." );
	using ( var scope = services.CreateScope() )
	{
		var db = scope.ServiceProvider.GetRequiredService<RtcDbContext>();
		Check( !await db.Members.AnyAsync( m => m.Id == 1 ), "Merged guest is physically deleted." );
		Check( ( await db.Members.SingleAsync( m => m.FirstName == "Earlier" && m.LastName == "Duplicate" ) ).MergedIntoMemberId == 100
			&& ( await db.PctGroups.Include( g => g.Members ).SingleAsync( g => g.Name == "Archived merge fixture" ) ).Members.Select( m => m.MemberId ).SequenceEqual( [ 100 ] ),
			"Earlier merge references and historical group member IDs point to the survivor without duplicates." );
		var visit = await db.BookingPlayers.SingleAsync( p => p.Name.StartsWith( "=Formula" ) );
		Check( visit.MemberId == 100 && !visit.IsMember && visit.GuestFeeWaived && visit.GuestFeeCents == 1000, "Merge retains guest fee and booking snapshots." );
	}
	Check( ( await client.GetAsync( members + "/member/1/Activity/1" ) ).StatusCode == HttpStatusCode.NotFound, "Merged source activity is no longer accessible." );
	var indoorPct = await client.GetStringAsync( "/admin/indoor/pct-groups/group" );
	var outdoorPct = await client.GetStringAsync( "/admin/outdoor/pct-groups/group" );
	Check( !indoorPct.Contains( ">Outdoor Only<" ) && outdoorPct.Contains( ">Outdoor Only<" ), "PCT choices require membership at that group's site." );
	var invalidPct = await PostAsync( "/admin/indoor/pct-groups/group", new() { ["Input.Name"] = "Invalid PCT", ["Input.MemberIds[0]"] = "100", ["Input.MemberIds[1]"] = "102" } );
	Check( invalidPct.StatusCode == HttpStatusCode.OK && ( await invalidPct.Content.ReadAsStringAsync() ).Contains( "Add at least 2 members" ), "A forged other-site member cannot satisfy PCT membership requirements." );
	var guestPrimary = Fields( "Primary", "Member", 1 );
	guestPrimary[ "Input.Memberships[0].DueId" ] = "";
	Check( ( await ( await PostAsync( members + "/member/100", guestPrimary ) ).Content.ReadAsStringAsync() ).Contains( "PCT groups" ), "Existing PCT members cannot become guests at that site without leaving the group." );

	var typeChange = Fields( "Primary", "Member", 1 );
	var householdReturnUrl = members + "?view=members&sort=name&dir=desc";
	typeChange["ReturnUrl"] = householdReturnUrl;
	var warning = await PostAsync( members + "/member/100", typeChange );
	var warningHtml = await warning.Content.ReadAsStringAsync();
	static string Confirmation( string html ) => Regex.Match( html, "name=\"ConfirmHouseholdChanges\" value=\"([^\"]+)\"" ).Groups[1].Value;
	var firstToken = Confirmation( warningHtml );
	Check( warning.StatusCode == HttpStatusCode.OK && firstToken.Length > 0 && warningHtml.Contains( "No changes have been saved" ), "Changing a household type requires an explicit save confirmation." );
	Check( warningHtml.Contains( $"href=\"{WebUtility.HtmlEncode( householdReturnUrl )}\" class=\"btn btn-secondary\"" ),
		"Household confirmation keeps the originating list's Cancel destination." );
	using ( var scope = services.CreateScope() )
	{
		var db = scope.ServiceProvider.GetRequiredService<RtcDbContext>();
		Check( ( await db.Memberships.SingleAsync( m => m.MemberId == 100 && m.SiteId == 1 ) ).MembershipDueId == 2
			&& await db.Memberships.CountAsync( m => m.PrimaryMemberId == 100 ) == 2, "An unconfirmed save leaves parent and children unchanged." );
		db.Memberships.Add( new Membership { MemberId = 102, SiteId = 1, MembershipDueId = 2, PrimaryMemberId = 100 } );
		await db.SaveChangesAsync();
	}
	typeChange["ConfirmHouseholdChanges"] = firstToken;
	var stale = await PostAsync( members + "/member/100", typeChange );
	var refreshed = await stale.Content.ReadAsStringAsync();
	Check( stale.StatusCode == HttpStatusCode.OK && Confirmation( refreshed ) != firstToken && refreshed.Contains( "Outdoor Only" ), "A changed household set requires a fresh confirmation." );
	typeChange["ConfirmHouseholdChanges"] = Confirmation( refreshed );
	var confirmedChange = await PostAsync( members + "/member/100", typeChange );
	Check( confirmedChange.StatusCode == HttpStatusCode.Redirect && confirmedChange.Headers.Location?.OriginalString == householdReturnUrl,
		"Confirmed type change saves and returns to the originating list." );
	using ( var scope = services.CreateScope() )
	{
		var db = scope.ServiceProvider.GetRequiredService<RtcDbContext>();
		var parent = await db.Memberships.SingleAsync( m => m.MemberId == 100 && m.SiteId == 1 );
		Check( parent.MembershipDueId == 1 && !parent.IsPrimary && !await db.Memberships.AnyAsync( m => m.PrimaryMemberId == 100 ), "Type change removes only the children's primary links." );
		var children = await db.Memberships.Where( m => new[] { 101, 102, 103 }.Contains( m.MemberId ) && m.SiteId == 1 ).ToListAsync();
		Check( children.Count == 3 && children.All( m => m.MembershipDueId == 2 && !m.IsPrimary && m.PrimaryMemberId is null )
			&& children.Single( m => m.MemberId == 101 ).NoCharge, "Detached children retain types and No Charge and are not silently promoted to primary." );
		Check( ( await db.Memberships.SingleAsync( m => m.MemberId == 103 && m.SiteId == 2 ) ).IsPrimary, "Detachment does not affect the other site's household." );
		Check( await db.BookingPlayers.AnyAsync( p => p.MemberId == 101 ), "Household detachment keeps existing bookings." );
	}
	Check( !( await client.GetStringAsync( members + "/member/100" ) ).Contains( "data-household-table" ), "A former primary no longer shows a household table." );
	var returnUrl = members + "?view=guests&q=Person&p=2&sort=contact&dir=desc";
	var returnList = await client.GetStringAsync( returnUrl );
	var memberLinks = Regex.Matches( returnList, "href=\"([^\"]*/members/member(?:/\\d+)?\\?[^\"]*)\"" )
		.Select( m => WebUtility.HtmlDecode( m.Groups[1].Value ) ).ToList();
	Check( memberLinks.Count > 1 && memberLinks.All( link => Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery( new Uri( client.BaseAddress!, link ).Query )["returnUrl"] == returnUrl ),
		"Add and edit links carry the list's view, filter, page and sort." );
	var editLink = memberLinks.First( link => Regex.IsMatch( link, "/member/\\d+\\?" ) );
	var returnEditor = await client.GetStringAsync( editLink );
	var encodedReturn = WebUtility.HtmlEncode( returnUrl );
	Check( returnEditor.Contains( $"href=\"{encodedReturn}\" class=\"btn btn-secondary\"" )
		&& Regex.IsMatch( returnEditor, "name=\"ReturnUrl\"[^>]*value=\"" + Regex.Escape( encodedReturn ) + "\"" ),
		"Cancel and the posted form preserve the originating list URL." );
	var auditEditor = await client.GetStringAsync( editLink.Split( '?' )[0] + "?returnUrl=" + Uri.EscapeDataString( auditReturn ) );
	Check( auditEditor.Contains( $"href=\"{encodedAuditReturn}\" class=\"btn btn-secondary\"" )
		&& Regex.IsMatch( auditEditor, "name=\"ReturnUrl\"[^>]*value=\"" + Regex.Escape( encodedAuditReturn ) + "\"" ),
		"Cancel and the posted form preserve the Guest Audit URL." );
	var invalidReturnFields = Fields( "", "Person", 1 );
	invalidReturnFields["ReturnUrl"] = returnUrl;
	var validation = await PostAsync( editLink, invalidReturnFields );
	Check( validation.StatusCode == HttpStatusCode.OK && ( await validation.Content.ReadAsStringAsync() ).Contains( $"href=\"{encodedReturn}\" class=\"btn btn-secondary\"" ),
		"Validation errors retain the list return context." );
	using ( var scope = services.CreateScope() )
	{
		var db = scope.ServiceProvider.GetRequiredService<RtcDbContext>();
		var id = int.Parse( Regex.Match( editLink, "/member/(\\d+)" ).Groups[1].Value, CultureInfo.InvariantCulture );
		var person = await db.Members.SingleAsync( m => m.Id == id );
		var fields = Fields( person.FirstName, person.LastName, 1 );
		fields["Input.Memberships[0].DueId"] = "";
		fields["Input.Email"] = person.Email!;
		fields["Input.Phone"] = person.Phone!;
		fields["ReturnUrl"] = returnUrl;
		var returned = await PostAsync( editLink, fields );
		Check( returned.StatusCode == HttpStatusCode.Redirect && returned.Headers.Location?.OriginalString == returnUrl,
			"Save redirects to the originating list, including sorting and filtering." );
		foreach ( var invalidUrl in new[] { "https://example.test/away", "//example.test/away", members + "/member/100" } )
		{
			fields["ReturnUrl"] = invalidUrl;
			var refused = await PostAsync( editLink.Split( '?' )[0], fields );
			Check( refused.Headers.Location?.OriginalString == members, "A return URL cannot navigate externally or build a member-to-member return chain." );
		}
		foreach ( var (target, expected) in new[]
		{
			( auditReturn, auditReturn ), ( audit, audit ), ( "/admin/club/reports", members ), ( audit + "/other", members ), ( audit + "-other?view=all", members )
		} )
		{
			fields["ReturnUrl"] = target;
			var routed = await PostAsync( editLink.Split( '?' )[0], fields );
			Check( routed.Headers.Location?.OriginalString == expected, "Save returns to a Guest Audit URL but refuses other report paths, sub-paths and lookalikes: " + target );
		}
	}
	var missingPage = await client.GetAsync( members + "?view=guests&q=DoesNotExist&p=2&sort=outdoor&dir=desc" );
	Check( missingPage.StatusCode == HttpStatusCode.Redirect && missingPage.Headers.Location?.OriginalString == members + "?view=guests&q=DoesNotExist&sort=outdoor&dir=desc",
		"A list page emptied by an edit falls back to a valid page while preserving filter and sort." );
	using ( var scope = services.CreateScope() )
	{
		var db = scope.ServiceProvider.GetRequiredService<RtcDbContext>();
		var parent = await db.Memberships.SingleAsync( m => m.MemberId == 103 && m.SiteId == 1 );
		parent.IsPrimary = true;
		parent.NoCharge = true;
		( await db.Memberships.SingleAsync( m => m.MemberId == 102 && m.SiteId == 1 ) ).PrimaryMemberId = 103;
		await db.SaveChangesAsync();
		var bookingsBefore = await db.BookingPlayers.AsNoTracking().OrderBy( p => p.Id )
			.Select( p => new { p.Id, p.MemberId, p.Name, p.IsMember, p.CourtRateId, p.RateCents, p.GuestFeeCents, p.GuestFeeWaived, p.PaidBy } ).ToListAsync();
		var remove = Fields( "Unassigned", "Household", 2 );
		remove["Input.Memberships[0].DueId"] = "";
		remove["Input.Memberships[0].NoCharge"] = "true";
		remove["Input.Memberships[1].DueId"] = "4";
		remove["Input.Memberships[1].PrimaryMemberId"] = "0";
		var removalWarning = await PostAsync( members + "/member/103", remove );
		var removalHtml = await removalWarning.Content.ReadAsStringAsync();
		Check( removalWarning.StatusCode == HttpStatusCode.OK && Confirmation( removalHtml ).Length > 0
			&& await db.Memberships.AnyAsync( m => m.MemberId == 103 && m.SiteId == 1 ), "Removing a primary's membership must wait for household confirmation." );
		remove["ConfirmHouseholdChanges"] = Confirmation( removalHtml );
		Check( ( await PostAsync( members + "/member/103", remove ) ).StatusCode == HttpStatusCode.Redirect, "Confirmed membership removal saves." );
		db.ChangeTracker.Clear();
		Check( !await db.Memberships.AnyAsync( m => m.MemberId == 103 && m.SiteId == 1 )
			&& ( await db.Memberships.SingleAsync( m => m.MemberId == 103 && m.SiteId == 2 ) ).IsPrimary, "Choosing Guest deletes only that site's membership and preserves the other site's primary." );
		var child = await db.Memberships.SingleAsync( m => m.MemberId == 102 && m.SiteId == 1 );
		Check( child.MembershipDueId == 2 && child.PrimaryMemberId is null && !child.IsPrimary, "Removing a primary's membership keeps the child's membership and clears its link." );
		var current = await BookingMembers.SearchAsync( db, "Unassigned Household", new( 2026, 12, 1 ), 1 );
		Check( current.Single().Guest && !current.Single().NoCharge, "A removed membership is immediately searchable as a guest without No Charge." );
		var bookingsAfter = await db.BookingPlayers.AsNoTracking().OrderBy( p => p.Id )
			.Select( p => new { p.Id, p.MemberId, p.Name, p.IsMember, p.CourtRateId, p.RateCents, p.GuestFeeCents, p.GuestFeeWaived, p.PaidBy } ).ToListAsync();
		Check( bookingsBefore.SequenceEqual( bookingsAfter ), "Removing a membership never rewrites historical booking snapshots." );
	}
	Console.WriteLine( "PASS: rendered pages, CSV, role restrictions, member save, household guard, and merge." );

	async Task<HttpResponseMessage> PostAsync( string path, Dictionary<string, string> fields )
	{
		var html = await client.GetStringAsync( path == "/admin/presentation" ? members : path );
		var token = Regex.Match( html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"" );
		Check( token.Success, "Antiforgery token present." );
		fields["__RequestVerificationToken"] = WebUtility.HtmlDecode( token.Groups[1].Value );
		var mode = Regex.Match( html, "name=\"FullMembership\"[^>]*value=\"([^\"]*)\"" );
		if ( mode.Success && !fields.ContainsKey( "FullMembership" ) ) fields["FullMembership"] = mode.Groups[1].Value;
		return await client.PostAsync( path, new FormUrlEncodedContent( fields ) );
	}
	static IEnumerable<int> MemberIds( string html ) => Regex.Matches( html, "href=\"/admin/club/members/member/(\\d+)(?:\\?[^\"]*)?\" class=\"admin-row-link\"" ).Select( match => int.Parse( match.Groups[ 1 ].Value, CultureInfo.InvariantCulture ) );
	static Dictionary<string, string> Fields( string first, string last, int due ) => new()
	{
		["Input.FirstName"] = first, ["Input.LastName"] = last,
		["Input.Memberships[0].DueId"] = due.ToString(), ["Input.Memberships[0].PrimaryMemberId"] = "",
		["Input.Memberships[1].DueId"] = "", ["Input.Memberships[1].PrimaryMemberId"] = ""
	};
}

static async Task SimpleMembershipChecksAsync( string address, IServiceProvider services )
{
	using var client = new HttpClient( new HttpClientHandler { AllowAutoRedirect = false, CookieContainer = new CookieContainer() } ) { BaseAddress = new Uri( address ) };
	using var scope = services.CreateScope();
	var db = scope.ServiceProvider.GetRequiredService<RtcDbContext>();
	var parent = new Member { FirstName = "Simple", LastName = "Primary" };
	var child = new Member { FirstName = "Simple", LastName = "Child" };
	var unassigned = new Member { FirstName = "Simple", LastName = "Unassigned" };
	db.Members.AddRange( parent, child, unassigned );
	db.Memberships.AddRange(
		new Membership { Member = parent, SiteId = 1, MembershipDueId = 2, IsPrimary = true },
		new Membership { Member = child, SiteId = 1, MembershipDueId = 2, PrimaryMember = parent },
		new Membership { Member = unassigned, SiteId = 1, MembershipDueId = 2 }
	);
	await db.SaveChangesAsync();
	var parentId = parent.Id;
	var childId = child.Id;
	var unassignedId = unassigned.Id;
	var path = $"/admin/club/members/member/{parentId}";
	var fields = Fields( "Simple", "Primary", true, false );
	fields["Input.Memberships[0].DueId"] = "3";
	fields["Input.Memberships[0].PrimaryMemberId"] = "103";
	fields["Input.Memberships[0].NoCharge"] = "true";
	Check( ( await PostAsync( path, fields ) ).StatusCode == HttpStatusCode.Redirect, "Simple save preserves existing household assignments without requiring hidden controls." );
	db.ChangeTracker.Clear();
	var saved = await db.Memberships.SingleAsync( m => m.MemberId == parentId );
	Check( saved.MembershipDueId == 2 && saved.IsPrimary && saved.PrimaryMemberId is null && saved.NoCharge
		&& ( await db.Memberships.SingleAsync( m => m.MemberId == childId ) ).PrimaryMemberId == parentId,
		"Simple save ignores forged type/primary inputs, preserves the household and saves No Charge." );
	Check( ( await PostAsync( $"/admin/club/members/member/{unassignedId}", Fields( "Simple", "Unassigned", true, false ) ) ).StatusCode == HttpStatusCode.Redirect,
		"A preserved unassigned household does not demand an unavailable primary picker in simple mode." );
	var createdFields = Fields( "Simple", "Both Sites", true, true );
	createdFields["Input.Memberships[0].NoCharge"] = "true";
	Check( ( await PostAsync( "/admin/club/members/member", createdFields ) ).StatusCode == HttpStatusCode.Redirect, "Simple mode creates memberships at both sites." );
	var created = await db.Members.Include( m => m.Memberships ).SingleAsync( m => m.FirstName == "Simple" && m.LastName == "Both Sites" );
	Check( created.Memberships.Single( m => m.SiteId == 1 ).MembershipDueId == 1
		&& created.Memberships.Single( m => m.SiteId == 2 ).MembershipDueId == 3
		&& created.Memberships.Single( m => m.SiteId == 1 ).NoCharge && !created.Memberships.Single( m => m.SiteId == 2 ).NoCharge,
		"New simple memberships use Indoor Individual and Outdoor Adult with independent No Charge settings." );
	var individual = await db.MembershipDues.SingleAsync( d => d.Id == 1 );
	var individualLabel = individual.Label;
	individual.Label = "Individual (renamed)";
	await db.SaveChangesAsync();
	var missing = await PostAsync( "/admin/club/members/member", Fields( "Missing", "Default", true, false ) );
	Check( missing.StatusCode == HttpStatusCode.OK && ( await missing.Content.ReadAsStringAsync() ).Contains( "active, non-household Individual" )
		&& !await db.Members.AnyAsync( m => m.FirstName == "Missing" && m.LastName == "Default" ), "Missing default type causes a visible error, never a guest or arbitrary-type fallback." );
	individual.Label = individualLabel;
	await db.SaveChangesAsync();

	await PostAsync( "/admin/presentation", new() { ["feature"] = "membership", ["enabled"] = "true", ["returnUrl"] = path } );
	var fullPage = await client.GetStringAsync( path );
	Check( fullPage.Contains( "data-membership-primary" ) && fullPage.Contains( "data-household-table" ), "Full mode reveals the preserved household." );
	await PostAsync( "/admin/presentation", new() { ["feature"] = "membership", ["enabled"] = "false", ["returnUrl"] = path } );
	var staleFull = new Dictionary<string, string>
	{
		["FullMembership"] = "true", ["Input.FirstName"] = "Simple", ["Input.LastName"] = "Primary",
		["Input.Memberships[0].DueId"] = "2", ["Input.Memberships[0].PrimaryMemberId"] = "0", ["Input.Memberships[0].NoCharge"] = "true",
		["Input.Memberships[1].DueId"] = "", ["Input.Memberships[1].PrimaryMemberId"] = ""
	};
	Check( ( await PostAsync( path, staleFull ) ).StatusCode == HttpStatusCode.Redirect, "A full-mode form still saves correctly after another tab switches its cookie to simple." );
	db.ChangeTracker.Clear();
	Check( ( await db.Memberships.SingleAsync( m => m.MemberId == parentId ) ).IsPrimary, "A changed cookie does not reinterpret omitted Member checkboxes as removal." );
	var removal = Fields( "Simple", "Primary", false, false );
	var warning = await PostAsync( path, removal );
	var warningHtml = await warning.Content.ReadAsStringAsync();
	var confirmation = Regex.Match( warningHtml, "name=\"ConfirmHouseholdChanges\" value=\"([^\"]+)\"" );
	Check( warning.StatusCode == HttpStatusCode.OK && confirmation.Success && !warningHtml.Contains( "data-household-table" ),
		"Simple mode still requires confirmation before detaching a hidden household." );
	removal["ConfirmHouseholdChanges"] = confirmation.Groups[1].Value;
	Check( ( await PostAsync( path, removal ) ).StatusCode == HttpStatusCode.Redirect, "Confirmed simple membership removal succeeds." );
	db.ChangeTracker.Clear();
	Check( !await db.Memberships.AnyAsync( m => m.MemberId == parentId )
		&& ( await db.Memberships.SingleAsync( m => m.MemberId == childId ) ).PrimaryMemberId is null, "Simple removal deletes only the membership and safely detaches children." );

	var duplicate = new Member { FirstName = "Merge", LastName = "Conflict" };
	db.Members.Add( duplicate );
	var booking = await db.Bookings.Include( b => b.Players ).FirstAsync( b => b.Players.Any() );
	var rateId = booking.Players[0].CourtRateId;
	booking.Players.Add( new BookingPlayer { Member = duplicate, Name = "Duplicate as booked", CourtRateId = rateId, GuestFeeCents = 500, PaidBy = PaymentMethod.Cash } );
	booking.Players.Add( new BookingPlayer { MemberId = created.Id, Name = "Member as booked", CourtRateId = rateId, IsMember = true } );
	await db.SaveChangesAsync();
	var before = await db.BookingPlayers.AsNoTracking().Where( p => p.BookingId == booking.Id )
		.Select( p => new { p.Id, p.MemberId, p.Name, p.IsMember, p.GuestFeeCents, p.PaidBy } ).OrderBy( p => p.Id ).ToListAsync();
	var conflict = await PostAsync( $"/admin/club/members/merge/{duplicate.Id}", new() { ["MemberId"] = created.Id.ToString( CultureInfo.InvariantCulture ) } );
	Check( conflict.StatusCode == HttpStatusCode.OK && ( await conflict.Content.ReadAsStringAsync() ).Contains( "Both people appear on the same booking" ), "Hard merge refuses same-booking duplicates." );
	var after = await db.BookingPlayers.AsNoTracking().Where( p => p.BookingId == booking.Id )
		.Select( p => new { p.Id, p.MemberId, p.Name, p.IsMember, p.GuestFeeCents, p.PaidBy } ).OrderBy( p => p.Id ).ToListAsync();
	Check( before.SequenceEqual( after ) && await db.Members.AnyAsync( m => m.Id == duplicate.Id ), "A refused merge changes neither people nor booking snapshots." );
	Console.WriteLine( "PASS: presentation defaults, simple membership persistence, stale forms, and hard-merge conflict handling." );

	async Task<HttpResponseMessage> PostAsync( string url, Dictionary<string, string> values )
	{
		var html = await client.GetStringAsync( url == "/admin/presentation" ? path : url );
		var token = Regex.Match( html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"" );
		Check( token.Success, "Antiforgery token present for simple-mode checks." );
		values["__RequestVerificationToken"] = WebUtility.HtmlDecode( token.Groups[1].Value );
		return await client.PostAsync( url, new FormUrlEncodedContent( values ) );
	}
	static Dictionary<string, string> Fields( string first, string last, bool indoor, bool outdoor ) => new()
	{
		["FullMembership"] = "false", ["Input.FirstName"] = first, ["Input.LastName"] = last,
		["Input.Memberships[0].IsMember"] = indoor.ToString(), ["Input.Memberships[1].IsMember"] = outdoor.ToString()
	};
}

sealed class FixedTime : TimeProvider
{
	public override DateTimeOffset GetUtcNow() => new( 2026, 12, 1, 18, 0, 0, TimeSpan.Zero );
}

sealed class NoEmail : IEmailSender
{
	public Task SendAsync( string to, string subject, string body, CancellationToken cancellationToken ) =>
		throw new InvalidOperationException( "These booking checks must not send email." );
}

sealed class VerificationAuth( IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder ) : AuthenticationHandler<AuthenticationSchemeOptions>( options, logger, encoder )
{
	protected override Task<AuthenticateResult> HandleAuthenticateAsync()
	{
		var role = Request.Headers["X-Verify-Role"].FirstOrDefault() ?? "Admin";
		if ( role == "Anonymous" ) return Task.FromResult( AuthenticateResult.NoResult() );
		var identity = new ClaimsIdentity( [ new( ClaimTypes.Name, "Verification" ), new( ClaimTypes.Email, "verify@example.test" ), new( ClaimTypes.Role, role ) ], Scheme.Name );
		return Task.FromResult( AuthenticateResult.Success( new AuthenticationTicket( new ClaimsPrincipal( identity ), Scheme.Name ) ) );
	}
}
