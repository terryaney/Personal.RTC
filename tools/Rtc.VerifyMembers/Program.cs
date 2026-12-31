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
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Rtc.Web.Configuration;
using Rtc.Web.Data;
using Rtc.Web.Infrastructure;
using Rtc.Web.Pages.Account;
using Rtc.Web.Pages.Admin;
using Rtc.Web.Pages.Admin.Accounting;
using Rtc.Web.Pages.Admin.Employees;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Admin.Members;
using Rtc.Web.Pages.Admin.Reports;
using Rtc.Web.Pages.Courts;
using Rtc.Web.Pages.Home;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo( "en-US" );
var preview = args.Contains( "--preview" );
var contentPreviews = args.Contains( "--content-previews" );
var staffHours = args.Contains( "--staff-hours" );
var root = Path.GetFullPath( Path.Combine( AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src" ) );
var data = Path.Combine( Path.GetTempPath(), "Rtc.VerifyMembers-" + Guid.NewGuid().ToString( "N" ) );
Directory.CreateDirectory( data );
var builder = WebApplication.CreateBuilder( new WebApplicationOptions { ContentRootPath = root } );
builder.WebHost.UseUrls( preview ? "http://127.0.0.1:5065" : "http://127.0.0.1:0" );
builder.Logging.SetMinimumLevel( LogLevel.Warning );
builder.Configuration.AddInMemoryCollection( new Dictionary<string, string?> { ["Rtc:DataPath"] = data, ["Rtc:Staff:99:Email"] = "verify@example.test", ["Rtc:Staff:99:Name"] = "Verification", ["Rtc:Staff:99:Pro"] = "verify-pro", ["Logging:LogLevel:Default"] = "Warning", ["Logging:LogLevel:Microsoft.EntityFrameworkCore"] = "Warning" } );
builder.Services.AddRtcData( builder.Configuration );
builder.Services.AddRtcSignIn( builder.Configuration );
builder.Services.AddSingleton<TimeProvider>( new FixedTime() );
builder.Services.AddSingleton<IEmailSender, NoEmail>();
builder.Services.AddSingleton<LogEmailSender>();
builder.Services.AddSingleton<SmtpEmailSender>();
builder.Services.AddSingleton<EmailOutbox>();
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
Mail.Outbox = app.Services.GetRequiredService<EmailOutbox>();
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
		db.AuditExempt = true;
		await SeedAsync( db );
		db.AuditExempt = false;
		if ( !contentPreviews && !staffHours )
		{
			await MembershipSchemaChecksAsync( db );
			await QueryChecksAsync( db );
			await ClosureChecksAsync( db );
			await BookingChecksAsync( db );
			await GuestPayerChecksAsync( db );
			TeachesChecks();
			await BookingAuditChecksAsync( db );
		}
	}
	if ( !contentPreviews && !staffHours ) await DraftChecksAsync( app.Services );

	await app.StartAsync();
	var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
	Console.WriteLine( $"Verification server: {address}" );
	if ( preview )
	{
		Console.WriteLine( $"Verification data: {data}" );
		await app.WaitForShutdownAsync();
	}
	else if ( contentPreviews )
	{
		await DataValueUpgradeChecksAsync( data );
		using var scope = app.Services.CreateScope();
		await ContentPreviewChecksAsync( address, scope.ServiceProvider.GetRequiredService<RtcDbContext>() );
	}
	else if ( staffHours )
	{
		using var scope = app.Services.CreateScope();
		await StaffHoursChecksAsync( address, scope.ServiceProvider.GetRequiredService<RtcDbContext>() );
	}
	else
	{
		await HttpChecksAsync( address, app.Services );
		await SimpleMembershipChecksAsync( address, app.Services );
		using var scope = app.Services.CreateScope();
		await TypedGuestChecksAsync( scope.ServiceProvider.GetRequiredService<RtcDbContext>() );
		await DropInChecksAsync( scope.ServiceProvider.GetRequiredService<RtcDbContext>() );
		await DropInListingChecksAsync( address, scope.ServiceProvider.GetRequiredService<RtcDbContext>() );
		await SiteSettingsChecksAsync( address, app.Services );
		await BookingCsvFeeChecksAsync( address, scope.ServiceProvider.GetRequiredService<RtcDbContext>() );
		await AutoScheduleChecksAsync( address, scope.ServiceProvider.GetRequiredService<RtcDbContext>() );
		await ReleaseChecksAsync( scope.ServiceProvider.GetRequiredService<RtcDbContext>() );
		await StaffHoursChecksAsync( address, scope.ServiceProvider.GetRequiredService<RtcDbContext>() );
		await ContentPreviewChecksAsync( address, scope.ServiceProvider.GetRequiredService<RtcDbContext>() );
		ThisWeekSpecialDayChecks();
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

static async Task SiteSettingsChecksAsync( string address, IServiceProvider services )
{
	using var scope = services.CreateScope();
	var db = scope.ServiceProvider.GetRequiredService<RtcDbContext>();
	var options = services.GetRequiredService<IOptionsMonitor<RtcOptions>>().CurrentValue;
	Check( options is { CourtAvailability: true, MemberSignIn: true }, "Court Availability and member sign-in are on." );

	var member = new Member { FirstName = "Setting", LastName = "Check", Email = "setting.check@example.test", Memberships = [ new() { SiteId = 1, MembershipDueId = await db.MembershipDues.Where( d => d.SiteId == 1 ).Select( d => d.Id ).FirstAsync(), IsPrimary = true } ] };
	db.Members.Add( member );
	var rates = new[] { ( 1, "court-time" ), ( 1, "prime-time" ), ( 2, "court-time" ) }.Select( r => new CourtRate { SiteId = r.Item1, Name = $"Home {r.Item2}", Key = r.Item2, Kind = CourtRateKind.Promotion, HourlyCents = 2400 } ).ToList();
	db.CourtRates.AddRange( rates );
	await db.SaveChangesAsync();
	var drill = await db.SitePrograms.SingleAsync( p => p.Slug == "tuesday-drill" );
	var dropIn = await BookingSave.SaveAsync( db, Mail.Outbox, await db.Sites.SingleAsync( s => s.Id == 1 ), new BookingSave.Input( "2026-12-02", 1050, 1140, "Program", [ new( 1050, [ 1 ] ) ], [], false, null, null, null, null, null, true, ProgramId: drill.Id ), "admin", new DateTime( 2026, 12, 1, 12, 0, 0 ), true );
	Check( dropIn.Saved != null, "Reserve a drop-in for Home: " + dropIn.Problem?.Message );
	using var visitor = new HttpClient( new HttpClientHandler { AllowAutoRedirect = false, CookieContainer = new CookieContainer() } ) { BaseAddress = new Uri( address ) };
	visitor.DefaultRequestHeaders.Add( "X-Verify-Role", "Anonymous" );
	using var staff = new HttpClient( new HttpClientHandler { AllowAutoRedirect = false } ) { BaseAddress = new Uri( address ) };
	staff.DefaultRequestHeaders.Add( "X-Verify-Role", "Content" );
	const string soon = "Online court availability coming soon.";

	async Task CourtsAsync( bool on )
	{
		foreach ( var path in new[] { "/courts/indoor", "/courts/indoor/schedule", "/courts/outdoor", "/courts/indoor?handler=Refresh", "/courts/indoor?handler=Dialog", "/courts/indoor?handler=Members&q=ch" } )
		{
			using var response = await visitor.GetAsync( path );
			Check( response.StatusCode == HttpStatusCode.NotFound != on, $"Court availability {( on ? "on" : "off" )}: a visitor's {path} gives {response.StatusCode}." );
		}
		foreach ( var path in new[] { "/", "/indoor", "/outdoor", "/pros", "/login" } )
		{
			var html = await visitor.GetStringAsync( path );
			Check( html.Contains( "/courts/" ) == on, $"Court availability {( on ? "on" : "off" )}: {path} {( on ? "links" : "has no link" )} to the courts page." );
			if ( path != "/login" ) Check( ( await staff.GetStringAsync( path ) ).Contains( "/courts/" ), $"Staff see the courts links on {path}." );
		}
		var home = await visitor.GetStringAsync( "/" );
		Check( home.Contains( soon ) != on && home.Contains( "60-Min Reservations" ) && home.Contains( "90-Min Reservations" ), "Home says availability is coming soon only while it's off, under the same headings." );
		Check( !on || home.Contains( "available </span>" ) && ( home.Contains( "spots filled" ) || home.Contains( "signed up" ) ), "Home shows open times and drop-in spots while availability is on." );
		Check( on || !home.Contains( "available </span>" ) && !home.Contains( "available until close" ) && !home.Contains( "spots filled" ) && !home.Contains( "signed up" ) && !home.Contains( "data-attend=" ) && home.Contains( "Upcoming Drop Ins" ), "Home lists drop-ins but shows no open times, spots or attend buttons while availability is off." );
		Check( !( await staff.GetStringAsync( "/" ) ).Contains( soon ), "Staff see the real lines on Home." );
		using var page = await staff.GetAsync( "/courts/indoor" );
		Check( page.IsSuccessStatusCode, "Staff open Court Availability." );

		var lost = await Rtc.Web.Pages.Errors.PageNotFound.LoadAsync( db, new FixedTime(), "/court-booking", options.ShowsCourts( new ClaimsPrincipal( new ClaimsIdentity() ) ) );
		Check( lost.CourtsPath is null != on && lost.Guesses.Any( g => g.Name == "Court Availability" ) == on, "The 404 page offers Court Availability only while it's on." );
	}

	async Task<bool> CodeSentAsync()
	{
		var before = Mail.Sent.Count;
		var token = Regex.Match( await visitor.GetStringAsync( "/login" ), "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"" );
		using var response = await visitor.PostAsync( "/login?handler=Send", new FormUrlEncodedContent( new Dictionary<string, string> { ["__RequestVerificationToken"] = WebUtility.HtmlDecode( token.Groups[1].Value ), ["Email"] = member.Email! } ) );
		Check( response.IsSuccessStatusCode && ( await response.Content.ReadAsStringAsync() ).Contains( "is registered, we sent it" ), "Sign In answers the same whether or not a code was sent." );
		return Mail.Sent.Skip( before ).Contains( member.Email! );
	}

	async Task<bool> StaysSignedInAsync()
	{
		using var request = services.CreateScope();
		var http = new DefaultHttpContext { RequestServices = request.ServiceProvider };
		const string cookies = Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationDefaults.AuthenticationScheme;
		var scheme = ( await request.ServiceProvider.GetRequiredService<IAuthenticationSchemeProvider>().GetSchemeAsync( cookies ) )!;
		var context = new Microsoft.AspNetCore.Authentication.Cookies.CookieValidatePrincipalContext( http, scheme, new(), new AuthenticationTicket( MemberPrincipal.Create( member ), cookies ) );
		await StaffPrincipal.ValidateAsync( context );
		return context.Principal is not null;
	}

	bool TopLink( string html ) => html.Contains( "rtc-util-signin" );
	var confirmed = NotificationTexts.Defaults().Single( n => n.Kind == NotificationKind.ReservationConfirmed );
	var cancelledRow = new[] { NotificationTexts.LinkRow( NotificationKind.ReservationCancelled, "~/courts/indoor" ) };

	try
	{
		await CourtsAsync( true );
		var page = await visitor.GetStringAsync( "/" );
		Check( TopLink( page ) && !page.Contains( "Staff Sign In" ), "Sign In shows in the top bar and footer while members can sign in." );
		Check( await CodeSentAsync() && await StaysSignedInAsync(), "A member gets a code and stays signed in." );
		Check( NotificationTexts.For( options, confirmed ).Closing!.Contains( "link above" ) && NotificationTexts.For( options, cancelledRow ).Single().Value == "Make New Reservation", "Member emails point to Court Availability." );

		options.CourtAvailability = false;
		await CourtsAsync( false );
		Check( NotificationTexts.For( options, confirmed ).Closing == "If you need to change your reservation, call the [Site](value) desk." && NotificationTexts.For( options, cancelledRow ).Count == 0, "Member emails drop Court Availability and keep the desk's phone." );

		options.CourtAvailability = true;
		options.MemberSignIn = false;
		page = await visitor.GetStringAsync( "/" );
		Check( !TopLink( page ) && page.Contains( "Staff Sign In" ), "Only the footer's Staff Sign In shows while members can't sign in." );
		Check( !await CodeSentAsync() && !await StaysSignedInAsync(), "A member gets no code and is signed out." );
		Check( !NotificationTexts.For( options, confirmed ).Closing!.Contains( "link above" ) && NotificationTexts.For( options, cancelledRow ).Single().Value == "View", "Member emails link to the page only to view it." );
	}
	finally
	{
		options.CourtAvailability = options.MemberSignIn = true;
	}

	db.ChangeTracker.Clear();
	db.AuditExempt = true;
	db.Bookings.RemoveRange( await db.Bookings.Where( b => b.SiteProgramId == drill.Id && b.Date == new DateOnly( 2026, 12, 2 ) ).ToListAsync() );
	db.CourtRates.RemoveRange( rates );
	db.Memberships.RemoveRange( await db.Memberships.Where( m => m.MemberId == member.Id ).ToListAsync() );
	db.Members.Remove( await db.Members.SingleAsync( m => m.Id == member.Id ) );
	await db.SaveChangesAsync();
	db.AuditExempt = false;
	Console.WriteLine( "PASS: Court Availability and member sign-in settings, on and off." );
}
static async Task StaffHoursChecksAsync( string address, RtcDbContext db )
{
	await DeskLogChecksAsync( address, db );
	await TeachingLogChecksAsync( address, db );
	await StringingLogChecksAsync( address, db );
	await AccountingChecksAsync( address, db );
	Console.WriteLine( "PASS: staff hours logs and accounting reports." );
}

static async Task EmployeesPageChecksAsync( HttpClient client, RtcDbContext db )
{
	const string email = "verify@example.test";
	var today = ClubTime.Today( new FixedTime() );
	var monday = today.AddDays( -( ( (int)today.DayOfWeek + 6 ) % 7 ) );
	DeskShift Shift( string staff, DateOnly date, int hours, bool processed ) => new()
	{
		StaffEmail = staff, StaffName = "Verification", Date = date, TimeIn = new( 6, 0 ), TimeOut = new( 6 + hours, 15 ), CreatedAt = DateTime.Now, ProcessedAt = processed ? DateTime.Now : null
	};
	DeskShift[] shifts = [ Shift( email, monday, 1, false ), Shift( email, monday.AddDays( -1 ), 2, true ), Shift( email, monday.AddDays( -7 ), 3, false ), Shift( email, monday.AddDays( -8 ), 4, true ), Shift( "other@example.test", monday, 9, false ) ];
	var before = await DeskTotalsAsync();
	db.DeskShifts.AddRange( shifts );
	await db.SaveChangesAsync();
	var after = await DeskTotalsAsync();
	db.DeskShifts.RemoveRange( shifts );
	await db.SaveChangesAsync();
	db.ChangeTracker.Clear();
	Check( after.Zip( before, ( a, b ) => a - b ).SequenceEqual( [ 1.25, 5.5, 4.5 ] ), "Employees totals this week, last week and not processed, for the signed-in person only." );

	async Task<double[]> DeskTotalsAsync()
	{
		var row = Regex.Match( await client.GetStringAsync( "/admin/employees" ), "<tr>(?:(?!</tr>).)*/admin/employees/desk(?:(?!</tr>).)*</tr>", RegexOptions.Singleline ).Value;
		return [ .. Regex.Matches( row, @">([\d.]+) hours<" ).Select( m => double.Parse( m.Groups[ 1 ].Value, System.Globalization.CultureInfo.InvariantCulture ) ) ];
	}
}

static async Task DeskLogChecksAsync( string address, RtcDbContext db )
{
	var me = new StaffLog.Person( "verify@example.test", "Verification" );
	var other = new StaffLog.Person( "other@example.test", "Other Person" );
	var day = new DateTime( 2026, 12, 1 );
	DateTime At( int hour, int minute ) => day.AddHours( hour ).AddMinutes( minute );
	static string Fields( IEnumerable<LogProblem> problems ) => string.Join( ",", problems.Select( p => p.Field ) );

	Check( DeskLog.RoundStart( At( 8, 7 ) ) == new TimeOnly( 8, 0 ) && DeskLog.RoundStart( At( 8, 8 ) ) == new TimeOnly( 8, 15 )
		&& DeskLog.RoundStart( At( 23, 58 ) ) == new TimeOnly( 23, 45 ) && DeskLog.RoundEnd( At( 16, 59 ) ) == new TimeOnly( 16, 45 ), "Desk shifts round the start to the nearest 15 minutes and the end down." );
	foreach ( var (text, hour, minute) in new[] { ( "4:15pm", 16, 15 ), ( "4:15", 16, 15 ), ( "415p", 16, 15 ), ( "8", 8, 0 ), ( "12", 12, 0 ), ( "12:30am", 0, 30 ), ( "1215 PM", 12, 15 ), ( "11:45 p.m.", 23, 45 ) } )
	{
		Check( TypedTime.Read( text ).Time == new TimeOnly( hour, minute ), $"Typed time {text}." );
	}
	foreach ( var text in new[] { null, "", "8:10", "13:00", "4:60pm", "noon", "4:15xm" } ) Check( TypedTime.Read( text ) is { Time: null, Problem: not null }, $"Typed time {text} is refused." );

	Check( ( await DeskLog.StartAsync( db, me, new( "8:15am" ), At( 8, 8 ) ) ).Saved is { Open: true }, "A shift starts at the rounded time." );
	Check( ( await DeskLog.StartAsync( db, me, new( "8:15am" ), At( 8, 20 ) ) ).Problems.Count == 1, "A second open shift is refused." );
	Check( ( await DeskLog.DialogAsync( db, me, At( 8, 20 ) ) ).TooSoon && ( await DeskLog.DialogAsync( db, me, day.AddDays( 1 ) ) ) is { Now: null, Day: not null }, "The dialog offers no End time too soon or for an earlier day." );
	Check( ( await DeskLog.EndAsync( db, me, new( "8:15am" ), At( 12, 0 ) ) ).Problems.Count == 1 && ( await DeskLog.EndAsync( db, me, new( "4:30pm" ), At( 12, 0 ) ) ).Problems.Single().Message
		== "The end can't be later than 4:15pm, 8 hours after the start. From 3:30pm on, you can end the shift up to one hour later than the current time.", "An end at the start or past the latest end is refused." );
	Check( DeskLog.LatestEnd( new( 8, 15 ), At( 9, 0 ) ) == new TimeOnly( 16, 15 ) && DeskLog.LatestEnd( new( 8, 15 ), At( 17, 5 ) ) == new TimeOnly( 18, 0 )
		&& DeskLog.LatestEnd( new( 8, 15 ), At( 15, 29 ) ) == new TimeOnly( 16, 15 ) && DeskLog.LatestEnd( new( 8, 15 ), At( 15, 30 ) ) == new TimeOnly( 16, 30 )
		&& DeskLog.LatestEnd( new( 18, 0 ), At( 18, 5 ) ) == new TimeOnly( 23, 45 ), "A shift can end 8 hours after its start or one hour from now, whichever is later, and by 11:45pm." );
	Check( ( await DeskLog.EndAsync( db, me, new( "12pm" ), At( 12, 5 ) ) ).Saved is { Open: false } ended && ended.Text.Contains( "3.75 hours" ), "Ending a shift logs its hours." );
	Check( ( await DeskLog.StartAsync( db, me, new( "11am" ), At( 12, 5 ) ) ).Problems.Count == 1, "A start inside a logged shift is refused." );

	Check( Fields( await DeskLog.SaveRowAsync( db, me, null, new( "", "", "" ), At( 18, 0 ) ) ) == "date,in,out", "A blank row lists all three problems at once." );
	Check( Fields( await DeskLog.SaveRowAsync( db, me, null, new( "2026-12-02", "8:10am", "7am" ), At( 18, 0 ) ) ) == "date,in", "A future date and a 10-minute step are both listed." );
	Check( Fields( await DeskLog.SaveRowAsync( db, me, null, new( "2026-12-01", "11am", "7:15pm" ), At( 18, 0 ) ) ) == "out,out", "A shift that ends past the latest end and overlaps lists both." );
	var early = new StaffLog.Person( "early@example.test", "Early Leaver" );
	Check( ( await DeskLog.StartAsync( db, early, new( "8am" ), At( 8, 0 ) ) ).Saved is not null
		&& ( await DeskLog.EndAsync( db, early, new( "6:30pm" ), At( 17, 20 ) ) ).Problems.Single().Message == "The end can't be later than 6:15pm." && ( await DeskLog.EndAsync( db, early, new( "4pm" ), At( 9, 0 ) ) ).Saved is { Open: false }, "A shift can be ended ahead of time." );
	Check( Fields( await DeskLog.SaveRowAsync( db, early, null, new( "2026-12-01", "5pm", "6pm" ), At( 16, 30 ) ) ) == "in", "A row can't start later than now, though its end can be." );
	Check( Fields( await DeskLog.SaveRowAsync( db, me, null, new( "2026-11-30", "8am", "" ), At( 18, 0 ) ) ) == "out", "A new row needs a Time Out." );
	Check( ( await DeskLog.SaveRowAsync( db, other, null, new( "2026-12-01", "8am", "12pm" ), At( 18, 0 ) ) ).Count == 0, "Two people can work the same hours." );
	Check( ( await DeskLog.SaveRowAsync( db, me, null, new( "2026-12-01", "12pm", "2pm" ), At( 18, 0 ) ) ).Count == 0, "Shifts can touch end to start." );

	var mine = await db.DeskShifts.SingleAsync( d => d.StaffEmail == me.Email && d.TimeIn == new TimeOnly( 12, 0 ) );
	var theirs = await db.DeskShifts.AsNoTracking().SingleAsync( d => d.StaffEmail == other.Email );
	db.ChangeTracker.Clear();
	mine = await db.DeskShifts.SingleAsync( d => d.Id == mine.Id );
	await db.Database.ExecuteSqlRawAsync( "UPDATE DeskShift SET ProcessedAt = '2026-12-01 18:00:00' WHERE Id = {0}", mine.Id );
	Check( ( await DeskLog.SaveRowAsync( db, me, mine, new( "2026-12-01", "12pm", "3pm" ), At( 18, 0 ) ) ).Single().Message == DeskLog.Processed, "A row processed after it was read refuses the edit." );
	db.ChangeTracker.Clear();
	mine = await db.DeskShifts.SingleAsync( d => d.Id == mine.Id );
	Check( mine.TimeOut == new TimeOnly( 14, 0 ) && !await StaffLog.DeleteAsync( db, mine ), "A processed row keeps its times and can't be deleted." );
	db.ChangeTracker.Clear();

	const string desk = "/admin/employees/desk";
	using var client = new HttpClient( new HttpClientHandler { AllowAutoRedirect = false, CookieContainer = new CookieContainer() } ) { BaseAddress = new Uri( address ) };
	await EmployeesPageChecksAsync( client, db );
	var page = await client.GetStringAsync( desk );
	Check( page.Contains( "Processed by accounting" ) && Regex.Matches( page, "data-log-row=" ).Count == 2 && !page.Contains( $"data-log-row=\"{theirs.Id}\"" ), "The Desk grid lists only the signed-in person's rows." );
	var token = WebUtility.HtmlDecode( Regex.Match( page, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)" ).Groups[ 1 ].Value );
	client.DefaultRequestHeaders.Add( "RequestVerificationToken", token );
	Check( ( await client.PostAsJsonAsync( $"{desk}?handler=Save&id={theirs.Id}", new DeskLog.RowInput( "2026-12-01", "8am", "9am" ) ) ).StatusCode == HttpStatusCode.NotFound
		&& ( await client.PostAsync( $"{desk}?handler=Delete&id={theirs.Id}", null ) ).StatusCode == HttpStatusCode.NotFound, "Another person's row can't be saved or deleted." );
	Check( ( await client.PostAsJsonAsync( $"{desk}?handler=Save", new DeskLog.RowInput( "2027-01-01", "x", "" ) ) ) is { StatusCode: HttpStatusCode.BadRequest } refused
		&& ( await refused.Content.ReadFromJsonAsync<List<LogProblem>>() )!.Count == 3, "The save returns every problem." );

	foreach ( var (role, shared, employees, dashboard, accounting) in new[] { ( "Bookings", false, true, true, false ), ( "Accounting", false, true, true, true ), ( "Bookings", true, false, true, false ), ( "Anonymous", false, false, false, false ) } )
	{
		client.DefaultRequestHeaders.Remove( "X-Verify-Role" );
		client.DefaultRequestHeaders.Remove( "X-Verify-Shared" );
		client.DefaultRequestHeaders.Add( "X-Verify-Role", role );
		if ( shared ) client.DefaultRequestHeaders.Add( "X-Verify-Shared", "true" );
		var who = $"{role}{( shared ? " (shared)" : "" )}";
		Check( ( await client.GetAsync( desk ) ).IsSuccessStatusCode == employees, $"{who} Employees policy." );
		foreach ( var path in new[] { "", "/teaching", "/desk", "/stringing" } ) Check( ( await client.GetAsync( $"/admin/accounting{path}" ) ).IsSuccessStatusCode == accounting, $"{who} Accounting policy{path}." );
		var home = await client.GetAsync( "/admin" );
		var text = await home.Content.ReadAsStringAsync();
		Check( home.IsSuccessStatusCode == dashboard && text.Contains( ">Employees</a>" ) == employees && text.Contains( ">Accounting</a>" ) == accounting && !text.Contains( "What Is Currently On Site" ) && !text.Contains( "current-season" ), $"{who} dashboard." );
		// The antiforgery token belongs to the sign-in it was made for.
		client.DefaultRequestHeaders.Remove( "RequestVerificationToken" );
		client.DefaultRequestHeaders.Add( "RequestVerificationToken", WebUtility.HtmlDecode( Regex.Match( text, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)" ).Groups[ 1 ].Value ) );
		if ( dashboard ) Check( ( await client.PostAsync( "/admin?handler=CurrentSeason", new FormUrlEncodedContent( [ new( "season", "auto" ) ] ) ) ).StatusCode == HttpStatusCode.Forbidden, $"{who} can't change Current Season." );
		Check( ( await client.GetStringAsync( "/pros" ) ).Contains( "data-desk-shift>" ) == employees, $"{who} staff menu." );
	}

	await db.DeskShifts.ExecuteDeleteAsync();
}

static async Task TeachingLogChecksAsync( string address, RtcDbContext db )
{
	db.AuditExempt = true;
	db.ChangeTracker.Clear();
	var me = new StaffLog.Person( "verify@example.test", "Verification" );
	var other = new StaffLog.Person( "other@example.test", "Other Person" );
	var now = ClubTime.Now( new FixedTime() );
	var date = DateOnly.FromDateTime( now ).AddDays( -40 );
	static string Fields( IEnumerable<LogProblem> problems ) => string.Join( ",", problems.Select( p => p.Field ) );
	static TeachingLog.PicksInput Picks( params TeachingLog.Pick[] picks ) => new( picks );

	foreach ( var (text, full, expected) in new (string?, int?, int?)[] { ( "", 90, 90 ), ( " 20 ", 90, 20 ), ( "90", 90, 90 ), ( "91", 90, null ), ( "0", 90, null ), ( "1.5", 90, null ), ( "-5", 90, null ), ( "20 min", 90, null ), ( "", null, null ), ( "720", null, 720 ), ( "721", null, null ) } )
	{
		Check( TypedMinutes.Read( text, full ) is var read && read.Minutes == expected && read.Problem is null == expected is not null, $"Typed minutes '{text}' of {full}." );
	}

	var indoor = await db.Sites.SingleAsync( s => s.Id == 1 );
	var outdoor = await db.Sites.SingleAsync( s => s.Id == 2 );
	var program = new SiteProgram { Site = indoor, Name = "Teaching Clinic", ShortName = "TC", Slug = "teaching-clinic", Levels = [ new() { Key = "L1", Name = "Big Dog" } ], NextKey = 2 };
	var court = new Court { Site = indoor, Number = 970, Name = "Court 970", Active = true };
	var outside = new Court { Site = outdoor, Number = 971, Name = "Court 971", Active = true };
	Booking Book( BookingType type, int start, DateOnly? on = null, Site? site = null, Action<Booking>? set = null )
	{
		var booking = new Booking { Site = site ?? indoor, Date = on ?? date, Start = new( start, 0 ), End = new( start + 1, 30 ), Type = type, CreatedBy = "verify", CreatedAt = now };
		booking.Segments.Add( new BookingSegment { Court = site == outdoor ? outside : court, Start = booking.Start, End = booking.End } );
		set?.Invoke( booking );
		db.Bookings.Add( booking );
		return booking;
	}
	var clinic = Book( BookingType.Program, 9, set: b => { b.SiteProgram = program; b.ProgramLevelKey = "L1"; b.ProgramName = "Old Name"; b.CourtDisplay = "Match Play"; } );
	var typed = Book( BookingType.Program, 11, set: b => { b.ProgramName = "Typed Class"; b.ProgramLevel = "Typed Class"; } );
	var early = Book( BookingType.BirthdayParty, 8, set: b => b.Instructor = "Someone Else" );
	var mine = Book( BookingType.BirthdayParty, 13, set: b =>
	{
		b.Instructor = "Verify Pro";
		b.Players.AddRange( [ new() { MemberId = 101, Name = "Dependent Member", Sort = 1 }, new() { MemberId = 100, Name = "Primary Member", Sort = 0 } ] );
	} );
	var rained = Book( BookingType.Program, 15, site: outdoor, set: b => { b.ProgramName = "Rained Out"; b.MovedInside = true; } );
	var moved = Book( BookingType.Program, 15, set: b => { b.ProgramName = "Rained Out"; b.RainFromBooking = rained; } );
	var out2 = Book( BookingType.Program, 17, site: outdoor, set: b => b.ProgramName = "Outside Class" );
	Book( BookingType.PrivateLesson, 19 );
	var later = Book( BookingType.Program, 12, on: DateOnly.FromDateTime( now ).AddDays( 1 ), set: b => b.ProgramName = "Tomorrow" );
	await db.SaveChangesAsync();
	db.ChangeTracker.Clear();

	async Task<IReadOnlyList<TeachingLog.Item>> ListAsync( StaffLog.Person person ) => await TeachingLog.ClassesAsync( db, person, date, "Verify Pro", now );
	var list = await ListAsync( me );
	Check( list.Select( i => i.Id ).SequenceEqual( [ clinic.Id, typed.Id, moved.Id, out2.Id, mine.Id, early.Id ] ), "Classes Taught lists classes by time, a rained-out class once, then this person's own parties, and no lessons." );
	Check( list[ 0 ] is { Title: "Teaching Clinic - Big Dog", ShortTitle: "TC - Big Dog", Detail: "Match Play", Courts: "Court 970", Time: "9:00am-10:30am", Full: 90, Logged: null } && list[ 1 ].Title == "Typed Class", "A class shows its current names, court line, courts, time and length." );
	Check( list[ 3 ].Courts == "Outdoor Court 971" && list[ 4 ].Detail == "for Primary Member, Dependent Member" && list[ 5 ].Detail is null, "Outdoor courts say so, and a party names its hosts, or nothing." );
	Check( ( await TeachingLog.ClassesAsync( db, me, DateOnly.FromDateTime( now ).AddDays( 1 ), null, now ) ).Count == 0, "A class that hasn't started isn't listed." );

	Check( ( await TeachingLog.RecordAsync( db, me, Picks(), now ) ).Problems.Count == 1, "Recording nothing is refused." );
	var refused = await TeachingLog.RecordAsync( db, me, Picks( new( clinic.Id, true, "91" ), new( typed.Id, true, "x" ), new( mine.Id, true, null ), new( later.Id, true, null ), new( rained.Id, true, null ) ), now );
	db.ChangeTracker.Clear();
	Check( Fields( refused.Problems ) == $"minutes-{clinic.Id},minutes-{typed.Id},," && refused.Problems[ 0 ].Message.Contains( "Big Dog" ) && !await db.TeachingEntries.AnyAsync(), "Every problem is listed and nothing saves." );
	var saved = await TeachingLog.RecordAsync( db, me, Picks( new( clinic.Id, true, "20" ), new( mine.Id, true, "" ) ), now );
	Check( saved.Saved is { Text: "Recorded 2 classes, 1.83 hours." } && saved.Saved.Lines.Count == 2, "Recording says how many classes and hours." );
	Check( ( await TeachingLog.RecordAsync( db, other, Picks( new TeachingLog.Pick( clinic.Id, true, null ) ), now ) ).Saved is not null, "Two people can log the same class." );
	db.ChangeTracker.Clear();
	var row = await db.TeachingEntries.SingleAsync( t => t.StaffEmail == me.Email && t.BookingId == clinic.Id );
	Check( row is { Kind: TeachingKind.Class, ClassName: "Teaching Clinic", LevelName: "Big Dog", Courts: "Court 970", Minutes: 20, ClassMinutes: 90 }
		&& await db.TeachingEntries.AnyAsync( t => t.Kind == TeachingKind.Party && t.Players == "Primary Member, Dependent Member" && t.Minutes == 90 ), "A row keeps its own copy of the class and hosts." );
	Check( ( await ListAsync( me ) )[ 0 ].Logged == 20 && ( await ListAsync( other ) )[ 0 ].Logged == 90, "The list shows only this person's minutes." );

	var again = await TeachingLog.RecordAsync( db, me, Picks( new( clinic.Id, true, "30" ), new( mine.Id, false, null ) ), now );
	Check( again.Saved?.Text == "Changed the minutes on 1 class; removed 1 class." && await db.TeachingEntries.CountAsync( t => t.StaffEmail == me.Email ) == 1, "Minutes change and an unchecked class is removed in one save." );

	Check( Fields( await TeachingLog.SaveRowAsync( db, me, null, new( "", "", "", "" ), now ) ) == "date,start,minutes,note", "A blank Other Teaching lists all four problems." );
	Check( Fields( await TeachingLog.SaveRowAsync( db, me, null, new( $"{now:yyyy-MM-dd}", "11:45pm", "721", "x" ), now ) ) == "start,minutes", "A later time today and too many minutes are both listed." );
	Check( ( await TeachingLog.SaveRowAsync( db, me, null, new( $"{date:yyyy-MM-dd}", "4:15pm", "45", " Ball machine lesson " ), now ) ).Count == 0
		&& await db.TeachingEntries.AnyAsync( t => t.Kind == TeachingKind.Other && t.Note == "Ball machine lesson" && t.ClassMinutes == null && t.BookingId == null ), "Other Teaching saves." );
	db.ChangeTracker.Clear();
	row = await db.TeachingEntries.SingleAsync( t => t.Id == row.Id );
	Check( ( await TeachingLog.SaveRowAsync( db, me, row, new( "2020-01-01", "1am", "", "Covered" ), now ) ).Count == 0 && row.Date == date && row.Start == new TimeOnly( 9, 0 ) && row.Minutes == 90 && row.Note == "Covered", "A class row's date and time never change; blank minutes are the full class." );

	const string teaching = "/admin/employees/teaching";
	using var client = new HttpClient( new HttpClientHandler { AllowAutoRedirect = false, CookieContainer = new CookieContainer() } ) { BaseAddress = new Uri( address ) };
	var page = await client.GetStringAsync( teaching );
	Check( Regex.Matches( page, "data-log-row=" ).Count == 2 && page.Contains( "Teaching Clinic - Big Dog" ) && ( await client.GetStringAsync( "/admin/employees" ) ).Contains( teaching ), "The Teaching grid lists only the signed-in person's rows." );
	client.DefaultRequestHeaders.Add( "RequestVerificationToken", WebUtility.HtmlDecode( Regex.Match( page, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)" ).Groups[ 1 ].Value ) );
	var theirs = await db.TeachingEntries.AsNoTracking().SingleAsync( t => t.StaffEmail == other.Email );
	Check( ( await client.PostAsJsonAsync( $"{teaching}?handler=Save&id={theirs.Id}", new TeachingLog.RowInput( null, null, "5", null ) ) ).StatusCode == HttpStatusCode.NotFound
		&& ( await client.PostAsync( $"{teaching}?handler=Delete&id={theirs.Id}", null ) ).StatusCode == HttpStatusCode.NotFound, "Another person's teaching can't be saved or deleted." );
	Check( ( await client.GetFromJsonAsync<List<TeachingLog.Item>>( $"{teaching}?handler=Classes&date={date:yyyy-MM-dd}" ) )!.Count == 6
		&& ( await client.GetAsync( $"{teaching}?handler=Classes&date=x" ) ).StatusCode == HttpStatusCode.BadRequest, "The dialog's list comes from the page." );
	Check( ( await client.PostAsJsonAsync( $"{teaching}?handler=Record", Picks( new TeachingLog.Pick( clinic.Id, true, "0" ) ) ) ).StatusCode == HttpStatusCode.BadRequest
		&& ( await client.PostAsJsonAsync( $"{teaching}?handler=Record", Picks( new TeachingLog.Pick( typed.Id, true, "15" ) ) ) ).IsSuccessStatusCode, "The dialog records." );
	Check( ( await client.GetStringAsync( "/pros" ) ).Contains( "data-classes-taught>" ), "Classes Taught is in the staff menu." );

	client.DefaultRequestHeaders.Add( "X-Verify-Email", other.Email );
	Check( ( await client.GetAsync( teaching ) ).StatusCode == HttpStatusCode.NotFound && ( await client.GetAsync( $"{teaching}?handler=Classes&date={date:yyyy-MM-dd}" ) ).StatusCode == HttpStatusCode.NotFound
		&& ( await client.GetAsync( "/admin/employees/desk" ) ).IsSuccessStatusCode && !( await client.GetStringAsync( "/admin/employees" ) ).Contains( teaching ), "Teaching Hours is not found for staff who aren't pros, even with teaching logged." );
	client.DefaultRequestHeaders.Remove( "X-Verify-Email" );
	foreach ( var (role, shared) in new[] { ( "Bookings", true ), ( "Anonymous", false ) } )
	{
		client.DefaultRequestHeaders.Remove( "X-Verify-Role" );
		client.DefaultRequestHeaders.Add( "X-Verify-Role", role );
		if ( shared ) client.DefaultRequestHeaders.Add( "X-Verify-Shared", "true" );
		Check( !( await client.GetAsync( $"{teaching}?handler=Classes&date={date:yyyy-MM-dd}" ) ).IsSuccessStatusCode && !( await client.GetStringAsync( "/pros" ) ).Contains( "data-classes-taught" ), $"{role} can't log teaching." );
		client.DefaultRequestHeaders.Remove( "X-Verify-Shared" );
	}

	db.ChangeTracker.Clear();
	row = await db.TeachingEntries.SingleAsync( t => t.Id == row.Id );
	await db.Database.ExecuteSqlRawAsync( "UPDATE TeachingEntry SET ProcessedAt = '2026-12-01 12:00:00' WHERE Id = {0}", row.Id );
	Check( ( await TeachingLog.SaveRowAsync( db, me, row, new( null, null, "10", null ), now ) ).Single().Message == TeachingLog.Processed, "Teaching processed after it was read refuses the edit." );
	db.ChangeTracker.Clear();
	Check( ( await TeachingLog.RecordAsync( db, me, Picks( new( clinic.Id, false, null ), new( typed.Id, false, null ) ), now ) ).Problems.Count == 1, "A processed class can't be unchecked." );
	db.ChangeTracker.Clear();
	Check( await db.TeachingEntries.CountAsync( t => t.StaffEmail == me.Email ) == 3 && !await StaffLog.DeleteAsync( db, await db.TeachingEntries.SingleAsync( t => t.Id == row.Id ) ), "Processed teaching stays." );
	db.ChangeTracker.Clear();

	db.Bookings.Remove( await db.Bookings.SingleAsync( b => b.Id == typed.Id ) );
	await db.SaveChangesAsync();
	db.ChangeTracker.Clear();
	Check( await db.TeachingEntries.AnyAsync( t => t.ClassName == "Typed Class" && t.BookingId == null && t.Minutes == 15 && t.ClassMinutes == 90 ), "Deleting a class keeps the hours logged for it." );

	await db.TeachingEntries.ExecuteDeleteAsync();
	await db.Bookings.Where( b => b.Date == date || b.Id == later.Id ).ExecuteDeleteAsync();
	await db.SitePrograms.Where( p => p.Slug == "teaching-clinic" ).ExecuteDeleteAsync();
	await db.Courts.Where( c => c.Number == 970 || c.Number == 971 ).ExecuteDeleteAsync();
	db.AuditExempt = false;
	db.ChangeTracker.Clear();
}

static async Task StringingLogChecksAsync( string address, RtcDbContext db )
{
	db.AuditExempt = true;
	db.ChangeTracker.Clear();
	var me = new StaffLog.Person( "verify@example.test", "Verification" );
	var other = new StaffLog.Person( "other@example.test", "Other Person" );
	var now = ClubTime.Now( new FixedTime() );
	var today = $"{now:yyyy-MM-dd}";
	static string Fields( IEnumerable<LogProblem> problems ) => string.Join( ",", problems.Select( p => p.Field ) );
	StringingLog.RowInput Row( string? player = "Sam Typed", string? tension1 = "55", string? string2 = null, string? tension2 = null ) =>
		new( today, player, "Blade 98", "Typed String", tension1, string2, tension2, null );

	var shop = new PriceGroup { SiteId = 1, Name = "Strings", Sort = 90 };
	db.PriceItems.AddRange( new PriceItem { PriceGroup = shop, Label = "Verify Gut", Sort = 2 }, new PriceItem { PriceGroup = shop, Label = "Verify Poly", Sort = 1 } );
	var guest = new Member { FirstName = "Strung", LastName = "Guest", CreatedAt = now };
	db.Members.Add( guest );
	await db.SaveChangesAsync();
	Check( ( await StringingLog.ShopStringsAsync( db ) ).Where( s => s.StartsWith( "Verify " ) ).SequenceEqual( [ "Verify Poly", "Verify Gut" ] ), "Strings come from the Pro Shop group in shop order." );

	foreach ( var (text, ok) in new[] { ( "29.9", false ), ( "30", true ), ( "70", true ), ( "70.1", false ), ( "55.25", false ), ( "55.5", true ), ( "", false ), ( "5e1", false ) } )
	{
		var tried = await StringingLog.SaveRowAsync( db, me, null, Row( tension1: text ), now );
		Check( tried.Count == 0 == ok && ( ok || Fields( tried ) == "tension1" ), $"Tension '{text}'." );
	}
	await db.StringingEntries.ExecuteDeleteAsync();
	db.ChangeTracker.Clear();

	Check( Fields( await StringingLog.SaveRowAsync( db, me, null, new( "", "", "", "", "", "", "52.25", new string( 'x', 501 ) ), now ) ) == "date,player,racquet,string1,tension1,tension2,string2,note", "A blank racquet lists every problem at once." );
	Check( Fields( await StringingLog.SaveRowAsync( db, me, null, Row() with { Date = $"{now.AddDays( 1 ):yyyy-MM-dd}", Player = $"member:{int.MaxValue}" }, now ) ) == "date,player", "A future date and a missing member are refused." );

	var recorded = await StringingLog.RecordAsync( db, me, Row( $"member:{guest.Id}", "55", "Head Lynx" ) with { Date = "2020-01-01" }, now );
	Check( recorded.Saved is { Player: "Strung Guest", Strings: "Typed String 55.0 / Head Lynx 55.0" }, "Strung a Racquet records a member's hybrid." );
	Check( ( await StringingLog.SaveRowAsync( db, me, null, Row( "  Typed Guest  ", "48.5" ), now ) ).Count == 0 && ( await StringingLog.SaveRowAsync( db, other, null, Row(), now ) ).Count == 0, "A typed player and string save." );
	db.ChangeTracker.Clear();
	var row = await db.StringingEntries.SingleAsync( s => s.StaffEmail == me.Email && s.MemberId == guest.Id );
	Check( row.Date == DateOnly.FromDateTime( now ) && row is { PlayerName: "Strung Guest", Tension1: 55m, Tension2: null, String2: "Head Lynx" }
		&& await db.StringingEntries.AnyAsync( s => s.PlayerName == "Typed Guest" && s.MemberId == null && s.Tension1 == 48.5m && s.String2 == null ), "The dialog logs today, and a row keeps its names." );

	const string stringing = "/admin/employees/stringing";
	using var client = new HttpClient( new HttpClientHandler { AllowAutoRedirect = false, CookieContainer = new CookieContainer() } ) { BaseAddress = new Uri( address ) };
	var page = await client.GetStringAsync( stringing );
	Check( Regex.Matches( page, "data-log-row=" ).Count == 2 && page.Contains( "Verify Poly" ) && ( await client.GetStringAsync( "/admin/employees" ) ).Contains( stringing ), "The grid lists only the signed-in person's rows." );
	client.DefaultRequestHeaders.Add( "RequestVerificationToken", WebUtility.HtmlDecode( Regex.Match( page, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)" ).Groups[ 1 ].Value ) );
	var theirs = await db.StringingEntries.AsNoTracking().SingleAsync( s => s.StaffEmail == other.Email );
	Check( ( await client.PostAsJsonAsync( $"{stringing}?handler=Save&id={theirs.Id}", Row() ) ).StatusCode == HttpStatusCode.NotFound
		&& ( await client.PostAsync( $"{stringing}?handler=Delete&id={theirs.Id}", null ) ).StatusCode == HttpStatusCode.NotFound, "Another person's racquet can't be saved or deleted." );
	var found = await client.GetFromJsonAsync<List<StringingModel.Player>>( $"{stringing}?handler=Members&q=Strung+Guest" );
	Check( found is [ { Text: "Strung Guest", Chip: "Guest" } ] && found[ 0 ].Value == $"member:{guest.Id}"
		&& ( await client.GetFromJsonAsync<List<StringingModel.Player>>( $"{stringing}?handler=Members&q=Strung+Guest&plain=true" ) ) is [ { Text: "Strung Guest (guest)", Chip: null } ], "The player search finds guests." );
	Check( ( await client.PostAsJsonAsync( $"{stringing}?handler=Record", Row( tension1: "70.1" ) ) ).StatusCode == HttpStatusCode.BadRequest
		&& ( await client.PostAsJsonAsync( $"{stringing}?handler=Record", Row() ) ).IsSuccessStatusCode, "The dialog records." );
	Check( ( await client.GetStringAsync( "/pros" ) ).Contains( "data-strung>" ), "Strung a Racquet is in the staff menu." );

	foreach ( var (role, shared) in new[] { ( "Bookings", true ), ( "Anonymous", false ) } )
	{
		client.DefaultRequestHeaders.Remove( "X-Verify-Role" );
		client.DefaultRequestHeaders.Add( "X-Verify-Role", role );
		if ( shared ) client.DefaultRequestHeaders.Add( "X-Verify-Shared", "true" );
		Check( !( await client.GetAsync( stringing ) ).IsSuccessStatusCode && !( await client.GetAsync( $"{stringing}?handler=Members&q=a" ) ).IsSuccessStatusCode
			&& !( await client.GetAsync( $"{stringing}?handler=Dialog" ) ).IsSuccessStatusCode && !( await client.PostAsJsonAsync( $"{stringing}?handler=Record", Row() ) ).IsSuccessStatusCode
			&& !( await client.GetStringAsync( "/pros" ) ).Contains( "data-strung" ), $"{role} can't log racquets." );
		client.DefaultRequestHeaders.Remove( "X-Verify-Shared" );
	}
	client.DefaultRequestHeaders.Remove( "X-Verify-Role" );

	var merge = $"/admin/club/members/merge/{guest.Id}";
	var mergePage = await client.GetStringAsync( merge );
	var token = WebUtility.HtmlDecode( Regex.Match( mergePage, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)" ).Groups[ 1 ].Value );
	var merged = await client.PostAsync( merge, new FormUrlEncodedContent( [ new( "MemberId", "100" ), new( "__RequestVerificationToken", token ) ] ) );
	db.ChangeTracker.Clear();
	row = await db.StringingEntries.SingleAsync( s => s.Id == row.Id );
	Check( merged.StatusCode == HttpStatusCode.Redirect && row is { MemberId: 100, PlayerName: "Strung Guest" }, "Merging a guest moves their racquets and keeps the logged name." );

	await db.Database.ExecuteSqlRawAsync( "UPDATE StringingEntry SET ProcessedAt = '2026-12-01 12:00:00' WHERE Id = {0}", row.Id );
	Check( ( await StringingLog.SaveRowAsync( db, me, row, Row(), now ) ).Single().Message == StringingLog.Processed, "A row processed after it was read refuses the edit." );
	db.ChangeTracker.Clear();
	row = await db.StringingEntries.SingleAsync( s => s.Id == row.Id );
	Check( row.PlayerName == "Strung Guest" && !await StaffLog.DeleteAsync( db, row ), "A processed racquet stays." );

	await db.StringingEntries.ExecuteDeleteAsync();
	await db.PriceItems.Where( i => i.PriceGroupId == shop.Id ).ExecuteDeleteAsync();
	await db.PriceGroups.Where( g => g.Id == shop.Id ).ExecuteDeleteAsync();
	db.AuditExempt = false;
	db.ChangeTracker.Clear();
}

static async Task AccountingChecksAsync( string address, RtcDbContext db )
{
	db.AuditExempt = true;
	db.ChangeTracker.Clear();
	var now = ClubTime.Now( new FixedTime() );
	var monday = ClubTime.Monday( DateOnly.FromDateTime( now ) ).AddDays( -7 );
	const string root = "/admin/accounting";
	using var client = new HttpClient( new HttpClientHandler { AllowAutoRedirect = false, CookieContainer = new CookieContainer() } ) { BaseAddress = new Uri( address ) };

	static string Token( string page ) => WebUtility.HtmlDecode( Regex.Match( page, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)" ).Groups[ 1 ].Value );
	static string Totals( string page ) => Regex.Replace( Regex.Replace( WebUtility.HtmlDecode( Regex.Match( page, "<p class=\"mb-0\" aria-live=\"polite\">(.*?)</p>", RegexOptions.Singleline ).Groups[ 1 ].Value ), "<[^>]+>", "" ), @"\s+", " " ).Trim();
	static bool Reads( string totals, string rows, string amount ) => totals.StartsWith( $"{rows} " ) && totals.Contains( $" · {amount} · " );
	static string AllUrl( string page ) => WebUtility.HtmlDecode( Regex.Match( page, "action=\"([^\"]*handler=All[^\"]*)\"" ).Groups[ 1 ].Value );
	static FormUrlEncodedContent Stamp( string page ) => new( [ new( "stamp", Regex.Match( page, "name=\"stamp\" value=\"([^\"]+)" ).Groups[ 1 ].Value ), new( "__RequestVerificationToken", Token( page ) ) ] );
	async Task<List<string[]>> CsvAsync( string url )
	{
		var lines = ( await client.GetStringAsync( url ) ).TrimStart( '\ufeff' ).Split( "\r\n", StringSplitOptions.RemoveEmptyEntries );
		if ( lines.Length == 1 ) lines = lines[ 0 ].Split( '\n', StringSplitOptions.RemoveEmptyEntries );
		return [ .. lines.Select( line => line[ 1..^1 ].Split( "\",\"" ) ) ];
	}
	static double Sum( List<string[]> csv, string column ) => csv.Skip( 1 ).Sum( r => r[ Array.IndexOf( csv[ 0 ], column ) ] is { Length: > 0 } text ? double.Parse( text, CultureInfo.InvariantCulture ) : 0 );
	Task<HttpResponseMessage> TickAsync( string page, string key, bool on ) => client.PostAsJsonAsync( $"{root}/{page}?handler=Processed&id={key}&on={on}", new { } );

	// Desk: 59 finished shifts and one open, over last week, for two people; one shift the day before and one after.
	DeskShift Shift( string who, DateOnly date, int start, bool open = false, bool processed = false ) => new()
	{
		StaffEmail = $"{who}@example.test", StaffName = who, Date = date, TimeIn = new( start, 0 ), TimeOut = open ? null : new( start, 45 ), CreatedAt = now, ProcessedAt = processed ? now : null
	};
	for ( var i = 0; i < 59; i++ ) db.DeskShifts.Add( Shift( i % 2 == 0 ? "ann" : "bob", monday.AddDays( i % 7 ), 6 + i / 7, processed: i < 5 ) );
	db.DeskShifts.AddRange( Shift( "ann", monday.AddDays( 6 ), 20, open: true ), Shift( "ann", monday.AddDays( -1 ), 6 ), Shift( "bob", monday.AddDays( 7 ), 6 ) );
	await db.SaveChangesAsync();
	db.ChangeTracker.Clear();

	var desk = await client.GetStringAsync( $"{root}/desk" );
	client.DefaultRequestHeaders.Add( "RequestVerificationToken", Token( desk ) );
	Check( Reads( Totals( desk ), "60 rows", "44.25 hours" ) && Totals( desk ).StartsWith( "60 rows (54 not processed, 1 still open) · 44.25 hours · " ), $"Desk Hours opens on last week with totals for every page: {Totals( desk )}" );
	Check( Regex.Matches( desk, "data-log-row=" ).Count == 50 && Regex.Matches( await client.GetStringAsync( $"{root}/desk?p=2" ), "data-log-row=" ).Count == 10, "A report shows 50 rows a page." );
	Check( WebUtility.HtmlDecode( desk ).Contains( "Mark all 54 unprocessed rows across 2 pages as processed?" ) && desk.Contains( "1 shift has no Time Out and will be skipped." ), "Make All Processed says how many rows and pages." );
	var csv = await CsvAsync( $"{root}/desk?handler=Csv" );
	Check( csv.Count == 61 && Sum( csv, "Hours" ) == 44.25 && string.Join( ",", csv[ 0 ] ) == "Date,Staff,Time In,Time Out,Hours,Processed", "The Desk CSV has every row and the same total." );
	var bob = await client.GetStringAsync( $"{root}/desk?staff=BOB@example.test" );
	Check( Reads( Totals( bob ), "29 rows", "21.75 hours" ) && Regex.IsMatch( bob, "<option value=\"bob@example.test\" selected" ) && ( await CsvAsync( $"{root}/desk?staff=bob@example.test&handler=Csv" ) ).Count == 30, "The Staff filter covers the page, its totals and the CSV." );
	Check( Totals( await client.GetStringAsync( $"{root}/desk?staff=bob@example.test&staff=ann@example.test" ) ).StartsWith( "60 rows" ), "The Staff filter takes several people." );
	Check( Reads( Totals( await client.GetStringAsync( $"{root}/desk?period=this" ) ), "1 row", "0.75 hours" )
		&& Totals( await client.GetStringAsync( $"{root}/desk?period=custom&from={monday.AddDays( -1 ):yyyy-MM-dd}&to={monday.AddDays( -1 ):yyyy-MM-dd}" ) ).StartsWith( "1 row" ), "This Week and Custom Dates." );
	foreach ( var bad in new[] { "period=custom", $"period=custom&from={monday:yyyy-MM-dd}&to={monday.AddDays( -1 ):yyyy-MM-dd}" } )
	{
		Check( ( await client.GetStringAsync( $"{root}/desk?{bad}" ) ).Contains( "alert-danger\" role=\"alert\">" ) && ( await client.GetAsync( $"{root}/desk?{bad}&handler=Csv" ) ).StatusCode == HttpStatusCode.BadRequest, $"A filter that can't run says why: {bad}." );
	}
	Check( ( await client.GetAsync( $"{root}/desk?period=year" ) ).StatusCode == HttpStatusCode.BadRequest && ( await client.GetAsync( $"{root}/desk?p=9" ) ).Headers.Location!.OriginalString.EndsWith( "p=2" ), "An unknown period is refused; a page past the end goes to the last." );

	var open = await db.DeskShifts.AsNoTracking().SingleAsync( d => d.TimeOut == null );
	Check( Regex.Matches( await client.GetStringAsync( $"{root}/desk?period=custom&from={open.Date:yyyy-MM-dd}&to={open.Date:yyyy-MM-dd}" ), "Shift still open" ).Count == 1, "An open shift's menu says why it can't be marked." );
	var first = await db.DeskShifts.AsNoTracking().FirstAsync( d => d.StaffEmail == "ann@example.test" && d.ProcessedAt != null );
	Check( ( await TickAsync( "desk", $"{open.Id}", true ) ).StatusCode == HttpStatusCode.BadRequest && ( await TickAsync( "desk", "999999", true ) ).StatusCode == HttpStatusCode.NotFound, "An open shift can't be processed." );
	Check( ( await client.PostAsJsonAsync( $"{root}/desk?handler=Save&id={first.Id}", new DeskLog.RowInput( $"{first.Date:yyyy-MM-dd}", "5am", "6:30am" ) ) ).IsSuccessStatusCode, "Accounting edits a processed row." );
	var edited = await db.DeskShifts.AsNoTracking().SingleAsync( d => d.Id == first.Id );
	Check( edited is { StaffName: "ann", UpdatedBy: "verify@example.test", ProcessedAt: not null } && edited.TimeOut == new TimeOnly( 6, 30 ), "The row stays its owner's, still processed, and records who changed it." );
	var annsNext = await db.DeskShifts.AsNoTracking().Where( d => d.StaffEmail == "ann@example.test" && d.Date == first.Date && d.Id != first.Id ).OrderBy( d => d.TimeIn ).FirstAsync();
	var clash = await client.PostAsJsonAsync( $"{root}/desk?handler=Save&id={first.Id}", new DeskLog.RowInput( $"{first.Date:yyyy-MM-dd}", "5am", SiteHours.Clock( annsNext.TimeOut!.Value ) ) );
	Check( clash.StatusCode == HttpStatusCode.BadRequest && ( await clash.Content.ReadAsStringAsync() ).Contains( "overlaps" ), "Accounting's edit is checked against the owner's other shifts." );
	Check( ( await client.PostAsync( $"{root}/desk?handler=Delete&id={first.Id}", null ) ).StatusCode == HttpStatusCode.Redirect && await db.DeskShifts.AnyAsync( d => d.Id == first.Id ), "A processed row can't be deleted." );
	Check( ( await TickAsync( "desk", $"{first.Id}", false ) ).IsSuccessStatusCode && await db.DeskShifts.AnyAsync( d => d.Id == first.Id && d.ProcessedAt == null && d.ProcessedBy == null ), "The check turns off." );

	Check( ( await client.PostAsync( AllUrl( desk ), Stamp( desk ) ) ).StatusCode == HttpStatusCode.Redirect && await db.DeskShifts.CountAsync( d => d.ProcessedAt != null ) == 4, "Make All Processed refuses a page whose rows have changed." );
	bob = await client.GetStringAsync( $"{root}/desk?staff=bob@example.test" );
	Check( ( await client.PostAsync( AllUrl( bob ), Stamp( bob ) ) ).Headers.Location!.OriginalString.Contains( "staff=bob" )
		&& await db.DeskShifts.CountAsync( d => d.StaffEmail == "bob@example.test" && d.ProcessedAt != null ) == 29, "Make All Processed marks only the filter's rows, and keeps the filter." );
	desk = await client.GetStringAsync( $"{root}/desk" );
	await client.PostAsync( AllUrl( desk ), Stamp( desk ) );
	Check( await db.DeskShifts.CountAsync( d => d.ProcessedAt != null && d.ProcessedBy == "verify@example.test" ) == 55 && await db.DeskShifts.CountAsync( d => d.ProcessedAt == null ) == 3, "Make All Processed marks every page and skips the open shift." );
	Check( ( await client.GetStringAsync( $"{root}/desk" ) ).Contains( "28 rows marked processed." ), "Its message counts only the rows it marked." );

	// Include Processed: what a Show listed stays listed, however it's processed since.
	static int Listed( string page ) => Regex.Matches( page, "data-log-row=" ).Count;
	static string FilterAddress( string page ) => WebUtility.HtmlDecode( Regex.Match( page, "data-log-filter=\"([^\"]+)" ).Groups[ 1 ].Value );
	static bool Outdated( string page ) => page.Contains( "data-filter-show=\"outdated\"" );
	var before = $"shown={now.AddHours( -2 ):yyyy-MM-ddTHH:mm:ss}";
	await db.DeskShifts.Where( d => d.ProcessedAt != null ).ExecuteUpdateAsync( s => s.SetProperty( d => d.ProcessedAt, now.AddHours( -1 ) ) );
	desk = await client.GetStringAsync( $"{root}/desk" );
	Check( Reads( Totals( desk ), "1 row", "0.00 hours" ) && !Outdated( desk ) && ( await CsvAsync( $"{root}/desk?handler=Csv" ) ).Count == 2, $"Processed rows are left out of the page, its totals and the CSV: {Totals( desk )}" );
	var all = await client.GetStringAsync( $"{root}/desk?processed=true" );
	Check( Reads( Totals( all ), "60 rows", "45.00 hours" ) && !Outdated( all ) && FilterAddress( all ).Contains( "processed=true" ) && ( await CsvAsync( $"{root}/desk?processed=true&handler=Csv" ) ).Count == 61, "Include Processed lists them all." );
	var kept = await client.GetStringAsync( $"{root}/desk?{before}" );
	var second = WebUtility.HtmlDecode( Regex.Match( kept, "href=\"([^\"]*p=2[^\"]*)\"" ).Groups[ 1 ].Value );
	Check( Totals( kept ).StartsWith( "60 rows" ) && Outdated( kept ) && second.Contains( "shown=" ) && Listed( await client.GetStringAsync( second ) ) == 10 && Listed( await client.GetStringAsync( FilterAddress( kept ) ) ) == 50, "Rows processed after Show stay, on every page and after a reload, and Show is offered again." );
	Check( WebUtility.HtmlDecode( await client.GetStringAsync( $"{root}/desk?staff=bob@example.test" ) ).Contains( "Everything here is processed. Turn on Include Processed to see it." ), "An empty report says when processed rows are left out." );
	Check( ( await TickAsync( "desk", $"{first.Id}", false ) ).IsSuccessStatusCode && ( await TickAsync( "desk", $"{first.Id}", true ) ).IsSuccessStatusCode && Totals( await client.GetStringAsync( FilterAddress( desk ) ) ).StartsWith( "2 rows" ), "A row processed at the moment of Show stays." );
	Check( ( await client.GetAsync( $"{root}/desk?shown=soon" ) ).StatusCode == HttpStatusCode.BadRequest, "A bad Show time is refused." );

	// The same filter on a person's own log.
	const string log = "/admin/employees/desk";
	await db.DeskShifts.ExecuteDeleteAsync();
	for ( var i = 0; i < 27; i++ ) db.DeskShifts.Add( Shift( "verify", monday.AddDays( i % 7 ), 6 + i / 7 ) );
	db.DeskShifts.AddRange( Shift( "verify", monday.AddDays( -60 ), 6 ), Shift( "verify", monday.AddDays( -61 ), 6, processed: true ), Shift( "bob", monday, 6 ) );
	await db.SaveChangesAsync();
	db.ChangeTracker.Clear();
	await db.DeskShifts.Where( d => d.ProcessedAt != null ).ExecuteUpdateAsync( s => s.SetProperty( d => d.ProcessedAt, now.AddHours( -1 ) ) );
	Check( Listed( await client.GetStringAsync( log ) ) == 25 && Listed( await client.GetStringAsync( $"{log}?p=2" ) ) == 3 && Listed( await client.GetStringAsync( $"{log}?processed=true&p=2" ) ) == 4, "A log opens on all dates without processed rows." );
	Check( Listed( await client.GetStringAsync( $"{log}?period=last&p=2" ) ) == 2 && Listed( await client.GetStringAsync( $"{log}?period=this" ) ) == 0
		&& Listed( await client.GetStringAsync( $"{log}?period=custom&from={monday.AddDays( -61 ):yyyy-MM-dd}&to={monday.AddDays( -60 ):yyyy-MM-dd}&processed=true" ) ) == 2, "A log's Period: Last Week, This Week and Custom Dates." );
	Check( ( await client.GetStringAsync( $"{log}?period=custom" ) ).Contains( "Choose both dates, From and To." ) && ( await client.GetAsync( $"{log}?period=year" ) ).StatusCode == HttpStatusCode.BadRequest
		&& ( await client.GetAsync( $"{root}/desk?period=all" ) ).StatusCode == HttpStatusCode.BadRequest, "A log's bad period says why or is refused, and reports have no All Dates." );
	Check( Totals( await client.GetStringAsync( $"{log}?p=2" ) ) == "28 rows (28 not processed) · 21.00 hours · All Dates"
		&& Totals( await client.GetStringAsync( $"{log}?period=last" ) ) == $"27 rows (27 not processed) · 20.25 hours · {monday:ddd, MMM d} - {monday.AddDays( 6 ):ddd, MMM d, yyyy}"
		&& Totals( await client.GetStringAsync( "/admin/employees/stringing" ) ) == "0 rows · 0 racquets · All Dates", "A log's totals cover its whole filter." );
	db.DeskShifts.Add( Shift( "verify", monday.AddDays( -70 ), 6, open: true ) );
	await db.SaveChangesAsync();
	db.ChangeTracker.Clear();
	Check( Totals( await client.GetStringAsync( log ) ).StartsWith( "29 rows (28 not processed, 1 still open) · 21.00 hours" ), "A log's totals count a shift still open." );
	await db.DeskShifts.Where( d => d.TimeOut == null ).ExecuteDeleteAsync();
	await db.DeskShifts.Where( d => d.StaffEmail == "verify@example.test" && d.Date >= monday ).ExecuteUpdateAsync( s => s.SetProperty( d => d.ProcessedAt, now.AddHours( -1 ) ) );
	var own = await client.GetStringAsync( $"{log}?{before}" );
	Check( Listed( own ) == 25 && Outdated( own ) && Listed( await client.GetStringAsync( $"{log}?{before}&p=2" ) ) == 4 && Listed( await client.GetStringAsync( log ) ) == 1, "Rows accounting processes after a person's Show stay until they show again." );
	var old = await db.DeskShifts.AsNoTracking().SingleAsync( d => d.StaffEmail == "verify@example.test" && d.ProcessedAt == null );
	Check( ( await client.PostAsync( $"{log}?handler=Delete&id={old.Id}&{before}&period=last", null ) ).Headers.Location!.OriginalString is var back && back.Contains( "period=last" ) && back.Contains( "shown=" ), "Deleting a row keeps the filter." );

	var indoor = await db.Sites.SingleAsync( s => s.Id == 1 );
	var outdoor = await db.Sites.SingleAsync( s => s.Id == 2 );
	var court = new Court { Site = indoor, Number = 972, Name = "Court 972", Active = true };
	var outside = new Court { Site = outdoor, Number = 973, Name = "Court 973", Active = true };
	db.Pros.Add( new Pro { Name = "Accounting Pro", Slug = "accounting-pro" } );
	Booking Lesson( DateOnly on, int start, string? instructor, Site? site = null, Action<Booking>? set = null )
	{
		var booking = new Booking { Site = site ?? indoor, Date = on, Start = new( start, 0 ), End = new( start, 20 ), Type = BookingType.PrivateLesson, Instructor = instructor, CreatedBy = "verify", CreatedAt = now };
		booking.Segments.Add( new BookingSegment { Court = site == outdoor ? outside : court, Start = booking.Start, End = booking.End } );
		booking.Players.Add( new() { MemberId = 100, Name = "Primary Member" } );
		set?.Invoke( booking );
		db.Bookings.Add( booking );
		return booking;
	}
	await db.Bookings.Where( b => b.Type == BookingType.PrivateLesson && b.Date >= monday.AddDays( -7 ) ).ExecuteDeleteAsync();
	var one = Lesson( monday, 9, " accounting pro " );
	var two = Lesson( monday, 10, "Accounting Pro", outdoor );
	var typed = Lesson( monday, 11, "Typed Name" );
	var blank = Lesson( monday, 12, null );
	var rained = Lesson( monday, 13, "Accounting Pro", outdoor, b => b.MovedInside = true );
	Lesson( monday, 13, "Accounting Pro", set: b => b.RainFromBooking = rained );
	var today = DateOnly.FromDateTime( now );
	Lesson( today, now.Hour, "Accounting Pro", set: b => b.End = TimeOnly.FromDateTime( now ).AddMinutes( 1 ) );
	db.TeachingEntries.Add( new() { Kind = TeachingKind.Class, StaffEmail = "ann@example.test", StaffName = "ann", ClassName = "Clinic", LevelName = "Big Dog", Courts = "Court 1", Date = monday, Start = new( 8, 0 ), Minutes = 20, ClassMinutes = 90, CreatedAt = now } );
	await db.SaveChangesAsync();
	db.ChangeTracker.Clear();

	var teaching = await client.GetStringAsync( $"{root}/teaching" );
	Check( Reads( Totals( teaching ), "6 rows", "2.00 hours" ) && Regex.Matches( teaching, "for Primary Member" ).Count == 5 && teaching.Contains( "Outdoor Court 973" ), $"Teaching Hours adds private lessons, a rained-out one once, and totals minutes before hours: {Totals( teaching )}" );
	Check( Regex.Matches( teaching, "data-row-menu" ).Count == 6 && WebUtility.HtmlDecode( teaching ).Contains( $"/courts/outdoor/schedule?date={monday:yyyy-MM-dd}&booking={two.Id}" )
		&& Regex.Matches( teaching, "Open Booking" ).Count == 5 && Regex.Matches( teaching, "handler=Delete" ).Count == 1 && Regex.Matches( teaching, "Mark Processed" ).Count == 6 && Regex.Matches( teaching, "data-log-done=\"Save As Processed\"" ).Count == 5,
		"Every row can be edited and marked; only a lesson has Open Booking, and it has no Delete." );
	Check( Totals( await client.GetStringAsync( $"{root}/teaching?period=this" ) ).StartsWith( "0 rows" ), "A lesson that hasn't ended isn't listed." );
	Check( Totals( await client.GetStringAsync( $"{root}/teaching?staff=accounting-pro" ) ).StartsWith( "3 rows" ) && teaching.Contains( ">Typed Name</option>" ) && teaching.Contains( ">No Instructor</option>" ), "A pro with no staff entry, a typed name and a blank instructor each appear." );
	csv = await CsvAsync( $"{root}/teaching?handler=Csv" );
	Check( csv.Count == 7 && Sum( csv, "Minutes" ) == 120 && csv[ 0 ].Contains( "Class Minutes" ) && csv.Count( r => r[ 3 ] == "Private" && r[ 5 ] == "Primary Member" ) == 5 && csv.Any( r => r[ 6 ] == "Court 1" && r[ 8 ] == "90" ), "The Teaching CSV has lessons, players and class minutes." );

	var staffed = new RtcOptions { Staff = [ new() { Email = "front@example.test", Name = "Front Desk", Pro = "accounting-pro", Shared = true }, new() { Email = "pro@example.test", Name = "Pro Staff", Pro = " Accounting-Pro " } ] };
	Check( ( await new PrivateLessons( db, new StaticOptions( staffed ) ).UnprocessedAsync( one.Id, now ) ) is { StaffEmail: "pro@example.test", StaffName: "Pro Staff" }, "A pro's lessons go to their own staff sign-in." );

	Check( ( await TickAsync( "teaching", $"b{one.Id}", true ) ).IsSuccessStatusCode && ( await TickAsync( "teaching", $"b{one.Id}", true ) ).IsSuccessStatusCode, "Marking a lesson twice is harmless." );
	var copy = await db.TeachingEntries.AsNoTracking().SingleAsync( t => t.Kind == TeachingKind.Private );
	Check( copy is { StaffEmail: "accounting-pro", Minutes: 20, ClassMinutes: 20, Players: "Primary Member", ClassName: "Private Lesson", ProcessedBy: "verify@example.test" } && copy.BookingId == one.Id, "Marking a lesson saves a copy of it." );
	await db.Bookings.Where( b => b.Id == one.Id ).ExecuteUpdateAsync( s => s.SetProperty( b => b.End, new TimeOnly( 9, 50 ) ) );
	Check( Reads( Totals( await client.GetStringAsync( $"{root}/teaching" ) ), "6 rows", "2.00 hours" ), "Changing a processed lesson's booking leaves its hours alone." );
	Check( ( await client.PostAsync( $"{root}/teaching?handler=Delete&id={copy.Id}", null ) ).StatusCode == HttpStatusCode.NotFound, "A lesson can't be deleted." );
	await TickAsync( "teaching", $"b{one.Id}", false );
	Check( !await db.TeachingEntries.AnyAsync( t => t.Kind == TeachingKind.Private ) && Reads( Totals( await client.GetStringAsync( $"{root}/teaching" ) ), "6 rows", "2.50 hours" ), "Unmarking a lesson goes back to its booking." );

	Task<HttpResponseMessage> SaveLessonAsync( string minutes, string? note ) => client.PostAsJsonAsync( $"{root}/teaching?handler=Save&id=b{one.Id}", new TeachingLog.RowInput( null, null, minutes, note ) );
	Check( ( await SaveLessonAsync( "51", null ) ).StatusCode == HttpStatusCode.BadRequest && !await db.TeachingEntries.AnyAsync( t => t.Kind == TeachingKind.Private ), "A lesson can't be saved longer than its booking, and a refused save leaves it unprocessed." );
	Check( ( await SaveLessonAsync( "35", "Left early" ) ).IsSuccessStatusCode && await db.TeachingEntries.AsNoTracking().SingleAsync( t => t.Kind == TeachingKind.Private ) is { Minutes: 35, ClassMinutes: 50, Note: "Left early", ProcessedBy: "verify@example.test" }
		&& await db.Bookings.AnyAsync( b => b.Id == one.Id && b.End == new TimeOnly( 9, 50 ) ), "Saving a lesson processes it with its own minutes and note, and leaves its booking alone." );
	teaching = WebUtility.HtmlDecode( await client.GetStringAsync( $"{root}/teaching" ) );
	Check( teaching.Contains( "This deletes the changes to this lesson (35 of 50 minutes and the note) and goes back to its booking." ) && Regex.Matches( teaching, "Clear Processed</button>" ).Count == 1, "Clearing an edited lesson says what it loses." );
	Check( ( await TickAsync( "teaching", $"b{one.Id}", false ) ).StatusCode == HttpStatusCode.BadRequest && await db.TeachingEntries.AnyAsync( t => t.Minutes == 35 ), "An edited lesson isn't cleared without the confirm." );
	Check( ( await SaveLessonAsync( "40", null ) ).IsSuccessStatusCode && await db.TeachingEntries.CountAsync( t => t.Kind == TeachingKind.Private && t.Minutes == 40 ) == 1, "A processed lesson can be edited again." );
	Check( ( await TickAsync( "teaching", $"b{one.Id}&confirmed=true", false ) ).IsSuccessStatusCode && Reads( Totals( await client.GetStringAsync( $"{root}/teaching" ) ), "6 rows", "2.50 hours" ), "Clearing an edited lesson goes back to its booking's length." );

	teaching = await client.GetStringAsync( $"{root}/teaching" );
	await db.Bookings.Where( b => b.Id == one.Id ).ExecuteUpdateAsync( s => s.SetProperty( b => b.End, new TimeOnly( 9, 20 ) ) );
	await client.PostAsync( AllUrl( teaching ), Stamp( teaching ) );
	Check( !await db.TeachingEntries.AnyAsync( t => t.ProcessedAt != null ), "A changed lesson stops Make All Processed too." );
	teaching = await client.GetStringAsync( $"{root}/teaching" );
	await client.PostAsync( AllUrl( teaching ), Stamp( teaching ) );
	Check( await db.TeachingEntries.CountAsync( t => t.ProcessedAt != null ) == 6 && Totals( await client.GetStringAsync( $"{root}/teaching" ) ).StartsWith( "6 rows (all processed) " ), "Make All Processed marks lessons with the rest." );
	Check( Regex.Matches( await client.GetStringAsync( $"{root}/teaching" ), "Clear Processed first." ).Count == 1, "A processed row can't be deleted." );

	db.Bookings.Remove( await db.Bookings.SingleAsync( b => b.Id == typed.Id ) );
	await db.SaveChangesAsync();
	db.ChangeTracker.Clear();
	var orphan = await db.TeachingEntries.AsNoTracking().SingleAsync( t => t.StaffName == "Typed Name" );
	Check( orphan is { BookingId: null, ProcessedAt: not null } && WebUtility.HtmlDecode( await client.GetStringAsync( $"{root}/teaching" ) ).Contains( "This lesson's booking was deleted, so clearing Processed removes the row." )
		&& ( await TickAsync( "teaching", $"{orphan.Id}", false ) ).StatusCode == HttpStatusCode.BadRequest && ( await TickAsync( "teaching", $"{orphan.Id}&confirmed=true", false ) ).IsSuccessStatusCode
		&& !await db.TeachingEntries.AnyAsync( t => t.Id == orphan.Id ), "Once its booking is deleted, a processed lesson stays until clearing it removes it." );

	await db.TeachingEntries.Where( t => t.Kind == TeachingKind.Private ).ExecuteUpdateAsync( s => s.SetProperty( t => t.StaffEmail, "verify@example.test" ) );
	Check( !( await client.GetStringAsync( "/admin/employees/teaching" ) ).Contains( "Private Lesson" ), "Processed lessons stay out of the pro's own log." );
	await db.TeachingEntries.ExecuteDeleteAsync();
	await db.Bookings.Where( b => b.Type == BookingType.PrivateLesson && b.CreatedBy == "verify" ).ExecuteDeleteAsync();
	await db.Courts.Where( c => c.Number == 972 || c.Number == 973 ).ExecuteDeleteAsync();
	await db.Pros.Where( p => p.Slug == "accounting-pro" ).ExecuteDeleteAsync();

	db.StringingEntries.Add( new() { StaffEmail = "ann@example.test", StaffName = "ann", Date = monday, PlayerName = "=Sam", Racquet = "Blade", String1 = "Poly", String2 = "Gut", Tension1 = 55, CreatedAt = now } );
	await db.SaveChangesAsync();
	db.ChangeTracker.Clear();
	var strung = await db.StringingEntries.AsNoTracking().SingleAsync();
	Check( Totals( await client.GetStringAsync( $"{root}/stringing" ) ).StartsWith( "1 row (1 not processed) · 1 racquet · " ), "Racquets Strung counts racquets in place of hours." );
	csv = await CsvAsync( $"{root}/stringing?handler=Csv" );
	Check( string.Join( ",", csv[ 1 ][ 1.. ] ) == "ann,'=Sam,Blade,Poly,55.0,Gut,55.0,,No", "The Stringing CSV gives a hybrid's own tension column and guards formulas." );
	Check( ( await client.PostAsJsonAsync( $"{root}/stringing?handler=Save&id={strung.Id}", new StringingLog.RowInput( $"{monday:yyyy-MM-dd}", "Sam", "Blade", "Poly", "52.5", null, null, "Fixed" ) ) ).IsSuccessStatusCode
		&& ( await TickAsync( "stringing", $"{strung.Id}", true ) ).IsSuccessStatusCode && await db.StringingEntries.AnyAsync( s => s.StaffName == "ann" && s.PlayerName == "Sam" && s.String2 == null && s.ProcessedAt != null ), "Accounting edits and marks a racquet." );
	await db.StringingEntries.ExecuteDeleteAsync();

	db.AuditExempt = false;
	db.ChangeTracker.Clear();
}
static async Task DataValueUpgradeChecksAsync( string data )
{
	var legacy = Directory.CreateDirectory( Path.Combine( data, "legacy" ) ).FullName;
	var files = new[] { BrochureDrafts.LiveFileName, BrochureDrafts.FileName( "indoor" ) };
	foreach ( var file in files )
	{
		await using var connection = new SqliteConnection( RtcDbContext.ConnectionString( legacy, file ) );
		await connection.OpenAsync();
		await using var command = connection.CreateCommand();
		command.CommandText = """
			CREATE TABLE SiteSeason (Id INTEGER PRIMARY KEY, SiteId INTEGER, Name TEXT);
			CREATE TABLE SiteProgram (Id INTEGER PRIMARY KEY, SiteId INTEGER, Name TEXT, IsDeleted INTEGER);
			CREATE TABLE Member (Id INTEGER PRIMARY KEY);
			CREATE TABLE BookingPlayer (Id INTEGER PRIMARY KEY, MemberId INTEGER, PaidBy TEXT);
			INSERT INTO BookingPlayer VALUES (1, 1, 'Cash');
			INSERT INTO SiteSeason VALUES (1, 1, 'Winter');
			INSERT INTO SiteProgram VALUES (1, 1, 'Junior Clinic', 0);
			""";
		await command.ExecuteNonQueryAsync();
	}

	await DataValueSchema.UpgradeAsync( legacy );
	await DataValueSchema.UpgradeAsync( legacy );
	foreach ( var file in files )
	{
		await using var connection = new SqliteConnection( RtcDbContext.ConnectionString( legacy, file ) );
		await connection.OpenAsync();
		await using var command = connection.CreateCommand();
		command.CommandText = "SELECT SiteSeason.Name || ' / ' || SiteProgram.Name FROM SiteSeason, SiteProgram WHERE SiteSeason.Key IS NULL AND SiteProgram.Key IS NULL";
		Check( Equals( await command.ExecuteScalarAsync(), "Winter / Junior Clinic" ), $"Upgrading {file} keeps the existing rows and leaves keys unset." );
		command.CommandText = "SELECT PaidBy FROM BookingPlayer WHERE PaidByMemberId IS NULL";
		Check( Equals( await command.ExecuteScalarAsync(), "Cash" ), $"Upgrading {file} adds the guest payer and keeps payments." );
		command.CommandText = "UPDATE SiteSeason SET Key = 'winter'; UPDATE SiteProgram SET Key = 'clinic';";
		Check( await command.ExecuteNonQueryAsync() == 2, $"{file} accepts season and program keys after upgrading." );
	}
	Console.WriteLine( "PASS: the additive Data Value Key upgrade preserves prior SQLite live and draft rows." );
}

static async Task ContentPreviewChecksAsync( string address, RtcDbContext db )
{
	db.ChangeTracker.Clear();
	var today = ClubTime.Today( TimeProvider.System );
	db.SiteSeasons.Add( new SiteSeason { SiteId = 1, Name = "Old Summer", Key = "old-summer", FirstDate = new( 2020, 6, 1 ), LastDate = new( 2020, 8, 31 ), BallMachineCount = 1 } );
	var season = await db.SiteSeasons.SingleAsync( s => s.Name == "Test Season" );
	season.FirstDate = today.AddDays( -10 );
	season.LastDate = today.AddDays( 10 );
	season.BallMachineCount = 2;
	season.Key = "current-season";
	var program = new SiteProgram
	{
		SiteId = 1, Name = "Preview Clinic", Slug = "preview-clinic", Levels = [ new() { Key = "L1", Name = "Beginner" }, new() { Key = "L2", Name = "Advanced" } ], NextKey = 3,
		Schedules = [ new ProgramSchedule { Key = "S1", Name = "Default Schedule", Hours = [ new HoursRow { Days = [ DayOfWeek.Thursday ], Cells = [
			new HoursCell { LevelKey = "L1", Times = [ new TimeRange { Start = new( 9, 0 ), End = new( 10, 0 ) } ] },
			new HoursCell { LevelKey = "L2", Times = [ new TimeRange { Start = new( 10, 0 ), End = new( 11, 0 ) } ] } ] } ] } ]
	};
	var occurrence = new EventOccurrence { Event = new Event { Title = "Preview Mixer", Slug = "preview-mixer" }, FirstDate = new( 2026, 12, 20 ) };
	var pro = new Pro { Slug = "preview-pro", Name = "Preview Pro", Bio = "Club pro biography." };
	var shop = new PriceGroup { SiteId = 1, Name = "Preview Strings" };
	db.SitePrograms.Add( program );
	db.EventOccurrences.Add( occurrence );
	db.MediaFiles.Add( new MediaFile { EventOccurrence = occurrence, FileName = "mixer.jpg", FilePath = "media/events/mixer.jpg", UploadedBy = "verification" } );
	db.Pros.Add( pro );
	db.PriceItems.Add( new PriceItem { PriceGroup = shop, Label = "Sample Strings", PriceCents = 2400 } );
	await db.SaveChangesAsync();

	using var admin = new HttpClient( new HttpClientHandler { AllowAutoRedirect = false, CookieContainer = new CookieContainer() } ) { BaseAddress = new Uri( address ) };
	async Task<HttpResponseMessage> PostAsync( string path, Dictionary<string, string> fields, string query = "" )
	{
		var token = Regex.Match( await admin.GetStringAsync( path ), "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"" );
		Check( token.Success, $"Antiforgery token present on {path}." );
		fields[ "__RequestVerificationToken" ] = WebUtility.HtmlDecode( token.Groups[ 1 ].Value );
		return await admin.PostAsync( path + query, new FormUrlEncodedContent( fields ) );
	}

	var editor = $"/admin/indoor/programs/program/{program.Id}";
	var details = new Dictionary<string, string> { [ "Input.Name" ] = program.Name, [ "Input.Key" ] = "preview-clinic", [ "Input.Membership" ] = "Required", [ "Input.Price" ] = "12.50" };
	using var savedDetails = await PostAsync( editor, details );
	Check( savedDetails.StatusCode == HttpStatusCode.Redirect, "Program Details saves its Data Value Key." );
	var levels = editor + "/levels";
	Check( !( await admin.GetStringAsync( levels ) ).Contains( "Save and Preview" ), "The Levels step has no Save and Preview." );
	using var livePreview = await PostAsync( levels, new()
	{
		[ "Input.Levels[0].Key" ] = "L1", [ "Input.Levels[0].Name" ] = "Unsaved Beginners", [ "Input.Levels[1].Key" ] = "L2", [ "Input.Levels[1].Name" ] = "Advanced",
		[ "Input.Levels[2].Name" ] = "", [ "Input.Levels[2].State" ] = "new"
	}, "?handler=SitePreview" );
	var livePreviewHtml = await livePreview.Content.ReadAsStringAsync();
	Check( livePreview.IsSuccessStatusCode && livePreviewHtml.Contains( "Unsaved Beginners" )
		&& ( await db.SitePrograms.AsNoTracking().SingleAsync( p => p.Id == program.Id ) ).Levels[ 0 ].Name == "Beginner",
		"The Levels preview shows unsaved levels, skips a nameless one and saves nothing." );
	var scheduleFields = new Dictionary<string, string>
	{
		[ "Input.Schedules[0].Index" ] = "0", [ "Input.Schedules[0].Name" ] = "Live Schedule", [ "Input.Schedules[0].Sessions[0].Name" ] = "Spring Session",
		[ "Input.Schedules[0].Sessions[0].Ranges[0].First" ] = "2027-03-01", [ "Input.Schedules[0].Sessions[0].Ranges[0].Last" ] = "2027-04-30",
		[ "Input.Schedules[0].Sessions[1].Name" ] = "Half Entered", [ "Input.Schedules[0].Sessions[1].Ranges[0].First" ] = "2027-05-01"
	};
	using var schedulePreview = await PostAsync( editor + "/schedules", scheduleFields, "?handler=SitePreview" );
	var scheduleHtml = await schedulePreview.Content.ReadAsStringAsync();
	Check( schedulePreview.IsSuccessStatusCode && scheduleHtml.Contains( "Spring Session" ) && !scheduleHtml.Contains( "Half Entered" ),
		"The Schedules preview shows a new session and leaves out one with no whole date range." );
	using var savedLevels = await PostAsync( levels, new()
	{
		[ "Input.Levels[0].Key" ] = "L1", [ "Input.Levels[0].Name" ] = "Beginners", [ "Input.Levels[0].DataValueKey" ] = "beginner"
	} );
	Check( savedLevels.StatusCode == HttpStatusCode.Redirect && savedLevels.Headers.Location?.OriginalString.EndsWith( "/schedules" ) == true,
		"Save and Continue saves the Levels step and opens Schedules." );

	db.SiteSeasons.Add( new SiteSeason { SiteId = 1, Name = "Test Season", Key = "current-season", FirstDate = today.AddYears( -2 ), LastDate = today.AddYears( -2 ).AddDays( 20 ), BallMachineCount = 4 } );
	await db.SaveChangesAsync();
	var values = DataValues.ByName( await DataValues.LoadAsync( db ) );
	Check( values[ "indoor.program.preview-clinic.price" ] == "$12.50" && values[ "indoor.program.preview-clinic.level.beginner.name" ] == "Beginners",
		"Program prices and level names are available under their saved keys." );
	Check( values[ "indoor.site.ball-machines" ] == "2" && values[ "indoor.season.old-summer.ball-machines" ] == "1" && values[ "indoor.season.current-season.ball-machines" ] == "2",
		"The automatic ball machine count follows the active season, keyed past seasons remain available, and a shared key names the season on today." );
	var siteSeasons = await db.SiteSeasons.AsNoTracking().Where( s => s.SiteId == 1 ).ToListAsync();
	var ended = Rtc.Web.Pages.Admin.Maintenance.NewSeasons.EndedSeasons( siteSeasons, today ).ToList();
	Check( ended.Any( s => s.Name == "Old Summer" && s.NewLast >= today ) && !ended.Any( s => s.Name == "Test Season" ),
		"Start lists an ended season with no later copy, suggests dates ending today or later, and skips one copied since." );
	var oldSummer = ended.Single( s => s.Name == "Old Summer" );
	Check( Rtc.Web.Pages.Admin.Maintenance.NewSeasons.Problem( siteSeasons, new Dictionary<int, Rtc.Web.Pages.Admin.Maintenance.NewSeasons.Input> { [ oldSummer.Id ] = new() { FirstDate = today, LastDate = today.AddDays( 5 ) } } ) is not null
		&& Rtc.Web.Pages.Admin.Maintenance.NewSeasons.Problem( siteSeasons, new Dictionary<int, Rtc.Web.Pages.Admin.Maintenance.NewSeasons.Input> { [ oldSummer.Id ] = new() { FirstDate = today.AddDays( 30 ), LastDate = today.AddDays( 60 ) } } ) is null,
		"New season dates can't overlap another season." );
	var dashboard = await admin.GetStringAsync( "/admin" );
	var startAction = Regex.Match( dashboard, "id=\"start-maintenance-indoor\"[\\s\\S]*?action=\"([^\"]+)\"" );
	var dashboardToken = Regex.Match( dashboard, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"" );
	Check( startAction.Success && dashboardToken.Success, "The dashboard's Start dialog offers Indoor's ended seasons." );
	using var entered = await admin.PostAsync( WebUtility.HtmlDecode( startAction.Groups[ 1 ].Value ), new FormUrlEncodedContent( new Dictionary<string, string>
	{
		[ "__RequestVerificationToken" ] = WebUtility.HtmlDecode( dashboardToken.Groups[ 1 ].Value ),
		[ $"newSeasons[{oldSummer.Id}].FirstDate" ] = today.AddDays( 30 ).ToString( "yyyy-MM-dd" ), [ $"newSeasons[{oldSummer.Id}].LastDate" ] = today.AddDays( 60 ).ToString( "yyyy-MM-dd" )
	} ) );
	var draftSeasons = await admin.GetStringAsync( "/admin/indoor/seasons" );
	Check( entered.StatusCode == HttpStatusCode.Redirect && Regex.Matches( draftSeasons, ">Old Summer<" ).Count == 2
		&& await db.SiteSeasons.CountAsync( s => s.Name == "Old Summer" ) == 1,
		"Start copies a ticked season into the draft with its new dates and leaves live alone." );
	var leave = Regex.Match( await admin.GetStringAsync( "/admin" ), "action=\"([^\"]*Leave[^\"]*)\"[^>]*>\\s*<button type=\"submit\" class=\"btn btn-outline-danger\">Discard", RegexOptions.IgnoreCase );
	Check( leave.Success, "The dashboard offers Discard once Indoor is in Seasonal Maintenance Mode." );
	using var discarded = await admin.PostAsync( WebUtility.HtmlDecode( leave.Groups[ 1 ].Value ), new FormUrlEncodedContent( new Dictionary<string, string>
	{
		[ "__RequestVerificationToken" ] = WebUtility.HtmlDecode( dashboardToken.Groups[ 1 ].Value )
	} ) );
	Check( discarded.StatusCode == HttpStatusCode.Redirect, "Discard leaves Seasonal Maintenance Mode." );

	var path = $"/admin/club/events/event/{occurrence.EventId}/occurrences/{occurrence.Id}";
	var occurrenceEditor = await admin.GetStringAsync( path );
	Check( occurrenceEditor.Contains( "data-site-preview-view" ) && occurrenceEditor.Contains( "<optgroup label=\"Home\"" ) && occurrenceEditor.Contains( "<optgroup label=\"Events\"" ),
		"The editor groups its preview choices by public page." );
	var eventFields = new Dictionary<string, string>
	{
		[ "Occurrence.FirstDate" ] = "2026-12-20", [ "Occurrence.Title" ] = "Unsaved Mixer Title", [ "Occurrence.Body" ] = "Join us for doubles.",
		[ "Occurrence.Who" ] = "All members", [ "Occurrence.ClosingSummary" ] = "The mixer filled every court."
	};
	foreach ( var (view, component, detail) in new[]
	{
		( "Details", "rtc-ev-band", "The mixer filled every court." ), ( "ComingUp", "rtc-ev-tiles", "rtc-ev-soon\">Tomorrow" ),
		( "EarlierThisYear", "rtc-ev-album", "The mixer filled every court." ), ( "ThisWeek", "rtc-week-days", "All members" ),
		( "Tomorrow", "rtc-week-spot", ">Tomorrow</h2>" ), ( "Today", "rtc-week-spot", ">Today</h2>" ),
		( "HavingABlast", "data-photo-viewer-modal", "Having a Blast!" ), ( "HadABlast", "data-photo-viewer-modal", "The mixer filled every court." )
	} )
	{
		using var eventPreview = await PostAsync( path, eventFields, $"?handler=SitePreview&view={view}" );
		var eventHtml = await eventPreview.Content.ReadAsStringAsync();
		Check( eventPreview.IsSuccessStatusCode && eventHtml.Contains( component ) && eventHtml.Contains( detail ), $"{view} renders its component from the unsaved form." );
		Check( !eventHtml.Contains( "More Events" ) && ( view == "Details" ) == eventHtml.Contains( "rtc-ev-band" ), $"{view} omits unrelated detail-page sections." );
		if ( view == "Today" ) Check( !eventHtml.Contains( "data-photo-viewer-modal" ) && !eventHtml.Contains( "mixer.jpg" ), "Today simulates the spotlight before gallery photos are added." );
	}
	eventFields.Remove( "Occurrence.ClosingSummary" );
	using var defaultPreview = await PostAsync( path, eventFields, "?handler=SitePreview" );
	Check( ( await defaultPreview.Content.ReadAsStringAsync() ).Contains( "Join us for doubles." ), "The default Details preview shows the event text when there is no closing summary." );
	occurrence.ClosingSummary = "The clinic cost [indoor.program.preview-clinic.price](value).";
	await db.SaveChangesAsync();
	details[ "Input.Key" ] = "different";
	using var lockedKey = await PostAsync( editor, details );
	Check( lockedKey.StatusCode == HttpStatusCode.OK && ( await db.SitePrograms.AsNoTracking().SingleAsync( p => p.Id == program.Id ) ).Key == "preview-clinic",
		"A Data Value Key in use in a closing summary cannot be renamed." );

	using var dues = await PostAsync( "/admin/indoor/membership", new() { [ "Input.ProcessingFee" ] = "27" }, "?handler=SitePreview" );
	var membershipHtml = await dues.Content.ReadAsStringAsync();
	Check( dues.IsSuccessStatusCode && membershipHtml.Contains( "27 processing fee" ) && membershipHtml.Contains( "Individual" ), "The Membership preview shows saved dues and the unsaved processing fee." );
	using var profile = await PostAsync( $"/admin/club/pros/pro/{pro.Id}", new() { [ "Input.Name" ] = "Preview Pro", [ "Input.Bio" ] = "Updated pro biography." }, "?handler=SitePreview" );
	var profileHtml = await profile.Content.ReadAsStringAsync();
	Check( profile.IsSuccessStatusCode && profileHtml.Contains( "Updated pro biography." ) && !profileHtml.Contains( "id=\"pros\"" ) && !profileHtml.Contains( "id=\"lessons\"" ),
		"The pro preview includes the unsaved bio with no other pros or lessons section." );
	var groupPaths = new[] { shop.Id, await db.PriceGroups.Where( g => g.Code == PriceGroup.PrivatesCode ).Select( g => g.Id ).SingleAsync() };
	foreach ( var id in groupPaths )
	{
		var html = await admin.GetStringAsync( $"/admin/indoor/pro-shop/groups/{id}" );
		Check( html.IndexOf( "data-site-preview=", StringComparison.Ordinal ) > html.LastIndexOf( "SortItems", StringComparison.Ordinal ), "The Pro Shop preview follows its items." );
	}
	Check( ( await admin.GetStringAsync( "/admin/club" ) ).Contains( "/admin/indoor/pro-shop" )
		&& !( await admin.GetStringAsync( "/admin/indoor" ) ).Contains( "/admin/indoor/pro-shop" )
		&& !( await admin.GetStringAsync( "/admin/outdoor" ) ).Contains( "/admin/outdoor/pro-shop" ), "Only the RTC area lists Pro Shop, backed by Indoor." );
	Console.WriteLine( "PASS: event, membership and live program step previews, dashboard Pro Shop, shared season keys, the Start new-seasons step and keyed data values." );
}

static void ThisWeekSpecialDayChecks()
{
	var thursday = new DateOnly( 2026, 12, 3 );
	var open = new SiteHours.Day( thursday, [ new SiteHours.Range( new TimeOnly( 7, 0 ), new TimeOnly( 21, 0 ) ) ], true );
	static HoursRow Row( string? label, int from, int to, string level ) => new()
	{
		Label = label, Days = [ DayOfWeek.Thursday ],
		Cells = [ new HoursCell { LevelKey = level, Times = [ new TimeRange { Start = new TimeOnly( from, 0 ), End = new TimeOnly( to, 0 ) } ] } ]
	};

	var program = new SiteProgram
	{
		Slug = "jd", Name = "Junior Development",
		Schedules = [ new ProgramSchedule { Name = "S1", Hours = [ Row( null, 16, 17, "L1" ), Row( null, 17, 18, "L2" ), Row( "Saturday Afternoon Live", 18, 20, "L1" ) ] } ]
	};

	var lines = Rtc.Web.Pages.Home.ThisWeek.ProgramItems( program, thursday, open ).OrderBy( l => l.Starts ).Select( l => $"{l.Item.Title}|{l.Item.Detail}" ).ToList();
	Check( lines.SequenceEqual( [ "Junior Development|4:00-6:00pm", "Saturday Afternoon Live|6:00-8:00pm" ] ), $"This Week lists a special day on its own line: {string.Join( "; ", lines )}" );

	program.Schedules[ 0 ].Hours.RemoveRange( 0, 2 );
	Check( Rtc.Web.Pages.Home.ThisWeek.ProgramItems( program, thursday, open ) is [ { Item.Title: "Saturday Afternoon Live" } ], "A program with only a special day shows just that line." );

	SpecialDayNotHeldChecks( thursday, open );
}

static void SpecialDayNotHeldChecks( DateOnly thursday, SiteHours.Day open )
{
	static TimeRange At( int from, int to ) => new() { Start = new TimeOnly( from, 0 ), End = new TimeOnly( to, 0 ) };
	var weekly = new HoursRow { Days = [ DayOfWeek.Thursday ], Cells = [ new() { LevelKey = "L1", Times = [ At( 16, 17 ) ] }, new() { LevelKey = "L2", Times = [ At( 17, 18 ) ] } ] };
	var special = new HoursRow { Key = "D3", Label = "Thursday Match Play", Days = [ DayOfWeek.Thursday ],
		Cells = [ new() { LevelKey = "L1", Times = [ At( 18, 19 ) ] }, new() { LevelKey = "L2", Times = [ At( 19, 20 ) ] } ] };
	var removed = new ClassSlot { SpecialKey = "D3", LevelKey = "L2", Day = DayOfWeek.Thursday, Start = new( 19, 0 ) };
	var session = new ProgramSession { Name = "Session 1", Ranges = [ new() { First = thursday.AddDays( -7 ), Last = thursday.AddDays( 7 ) } ], NotHeld = [ removed ] };
	var program = new SiteProgram
	{
		Slug = "md", Name = "Match Day", NextKey = 4,
		Levels = [ new() { Key = "L1", Name = "Beginner" }, new() { Key = "L2", Name = "Advanced" } ],
		Schedules = [ new ProgramSchedule { Key = "S1", Name = "Default", Hours = [ weekly, special ], Sessions = [ session ] } ]
	};

	Check( !session.Holds( "D3", "L2", DayOfWeek.Thursday, new( 19, 0 ) ) && session.Holds( null, "L2", DayOfWeek.Thursday, new( 19, 0 ) ) && session.Holds( "D3", "L1", DayOfWeek.Thursday, new( 18, 0 ) ),
		"A special day's class not held is told apart from a weekly class at the same time." );
	var held = HoursRow.Held( program.Schedules[ 0 ].Hours, session ).Single( r => r.Key == "D3" );
	Check( held.Cells.Single( c => c.LevelKey == "L2" ).Times.Count == 0 && held.Cells.Single( c => c.LevelKey == "L1" ).Times.Count == 1,
		"Weekly hours drop only the special day's class the session doesn't hold." );
	var lines = Rtc.Web.Pages.Programs.Sessions.NotHeldLines( program, program.Schedules[ 0 ], session );
	Check( lines is [ "No Thursday Match Play (Advanced) on Thursday 7:00-8:00pm" ], $"A special day's class not held names the special day: {string.Join( " | ", lines )}" );
	var menu = Rtc.Web.Pages.Admin.Programs.SchedulesModel.MenuClasses( program, program.Schedules[ 0 ] ).ToList();
	Check( menu.Select( m => $"{m.Item}|{m.Note}" ).SequenceEqual( [ "Beginner · Thursday · 4:00-5:00pm|", "Beginner · Thursday · 6:00-7:00pm|Thursday Match Play",
			"Advanced · Thursday · 5:00-6:00pm|", "Advanced · Thursday · 7:00-8:00pm|Thursday Match Play" ] )
		&& menu[ 3 ].Key == Rtc.Web.Pages.Admin.Programs.SchedulesModel.SlotKey( removed ) && menu[ 3 ].Key == "D3|L2|4|19:00",
		$"Remove a Class lists level · day · time by level in program order, a level's special day classes after its weekly ones. {string.Join( " | ", menu )}" );
	var items = Rtc.Web.Pages.Home.ThisWeek.ProgramItems( program, thursday, open ).Select( l => $"{l.Item.Title}|{l.Item.Detail}" ).ToList();
	Check( items.Contains( "Thursday Match Play|6:00-7:00pm" ), $"This Week leaves out a special day's class not held: {string.Join( "; ", items )}" );

	program.Levels = [ program.Levels[ 1 ] with { Key = "X2" }, program.Levels[ 0 ] with { Key = "X1" } ];
	program.Schedules = [ program.Schedules[ 0 ] with
	{
		Hours = [ weekly with { Cells = [ .. weekly.Cells.Select( c => c with { LevelKey = c.LevelKey == "L1" ? "X1" : "X2" } ) ] },
			special with { Key = "old", Cells = [ .. special.Cells.Select( c => c with { LevelKey = c.LevelKey == "L1" ? "X1" : "X2" } ) ] } ],
		Sessions = [ session with { NotHeld = [ removed with { SpecialKey = "old", LevelKey = "X2" }, removed with { SpecialKey = null, LevelKey = "X2", Start = new( 17, 0 ) } ] } ]
	} ];
	program.Rekey();
	var rekeyed = program.Schedules[ 0 ].Sessions[ 0 ].NotHeld;
	Check( program.Schedules[ 0 ].Hours[ 1 ].Key == "D4" && rekeyed.Count == 2 && rekeyed[ 0 ] is { SpecialKey: "D4", LevelKey: "L1" } && rekeyed[ 1 ] is { SpecialKey: null, LevelKey: "L1" },
		$"Rekey carries a session's removed classes to the new level and special day keys. {string.Join( " | ", rekeyed )}" );
}

static async Task ReleaseChecksAsync( RtcDbContext db )
{
	var site = await db.Sites.SingleAsync( s => s.Code == "indoor" );
	var date = new DateOnly( 2026, 12, 10 );
	var now = new DateTime( 2026, 12, 9, 12, 0, 0 );
	Court Make( int number ) => new() { Site = site, Number = number, Name = $"Court {number}", Active = true };
	var courts = new[] { Make( 960 ), Make( 961 ), Make( 962 ) };
	db.Courts.AddRange( courts );
	var booking = new Booking { Site = site, Date = date, Start = new( 13, 0 ), End = new( 15, 0 ), Type = BookingType.Program, ProgramName = "Release Demo", CreatedBy = "verify", CreatedAt = now };
	foreach ( var (court, from) in new[] { ( courts[ 0 ], 13 ), ( courts[ 1 ], 13 ), ( courts[ 2 ], 14 ) } )
	{
		var segment = new BookingSegment { Booking = booking, Court = court, Start = new( from, 0 ), End = new( 15, 0 ) };
		segment.FillSlots( date );
		booking.Segments.Add( segment );
	}
	db.Bookings.Add( booking );
	db.AuditExempt = true;
	await db.SaveChangesAsync();
	db.AuditExempt = false;

	try
	{
		static List<int> At( params int[] hours ) => [ .. hours.Select( h => h * 30 ) ];
		Dictionary<int, List<int>> Left( List<int> a, List<int> b, List<int> c ) => new() { [ 960 ] = a, [ 961 ] = b, [ 962 ] = c };
		int[] order = [ 960, 961, 962 ];
		Check( BookingRelease.Problem( Left( [], [], [] ), order ) == BookingRelease.AllOfIt
			&& BookingRelease.Problem( Left( At( 26, 27, 28, 29 ), [], At( 28, 29 ) ), order ) == BookingRelease.MiddleCourt
			&& BookingRelease.Problem( Left( At( 26, 28, 29 ), At( 26, 27, 28, 29 ), At( 28, 29 ) ), order ) == BookingRelease.MiddleTime
			&& BookingRelease.Problem( Left( At( 26 ), [], [] ), order ) is null
			&& BookingRelease.Problem( Left( At( 26 ), At( 29 ), [] ), order ) == BookingRelease.MiddleTime
			&& BookingRelease.Problem( Left( At( 27, 28, 29 ), At( 26, 27, 28, 29 ), [] ), order ) is null,
			"Release keeps something, never empties a middle court, and leaves no gap in a court's time or the booking's." );

		var all = await BookingRelease.ReleaseAsync( db, Mail.Outbox, site, new( booking.Id, [ .. booking.Segments.SelectMany( s => s.Slots ).Select( s => new BookingRelease.Cell( s.Court.Number, s.Slot * 30 ) ) ], null ), "verify", now, true, "Verify (verify@example.test)" );
		var middle = await BookingRelease.ReleaseAsync( db, Mail.Outbox, site, new( booking.Id, [ .. At( 26, 27, 28, 29 ).Select( m => new BookingRelease.Cell( 961, m ) ) ], null ), "verify", now, true, "Verify (verify@example.test)" );
		Check( all.Problem == BookingRelease.AllOfIt && middle.Problem == BookingRelease.MiddleCourt, $"Releasing everything or a middle court is refused. {all.Problem} | {middle.Problem}" );

		var late = await BookingRelease.LoadAsync( db, site, booking.Id, now.AddDays( BookingDialog.StaffPastDays + 2 ), false );
		var lateAdmin = await BookingRelease.LoadAsync( db, site, booking.Id, now.AddDays( BookingDialog.StaffPastDays + 2 ), true );
		var ended = await BookingRelease.LoadAsync( db, site, booking.Id, now.AddDays( 2 ), false );
		Check( late is { Slice: null, Problem: not null } && lateAdmin?.Slice is not null && ended?.Slice is not null,
			$"Staff release on an ended booking within the past-day limit, Admin on any day. {late?.Problem}" );
		var slice = ( await BookingRelease.LoadAsync( db, site, booking.Id, now, false ) )?.Slice;
		var done = await BookingRelease.ReleaseAsync( db, Mail.Outbox, site, new( booking.Id, [ new( 962, 840 ), new( 962, 870 ), new( 960, 780 ) ], "Low turnout" ), "verify", now, true, "Verify (verify@example.test)" );
		db.ChangeTracker.Clear();
		var after = await db.Bookings.AsNoTracking().Where( b => b.Id == booking.Id )
			.Select( b => new { b.Start, b.End, Segments = b.Segments.OrderBy( s => s.Court.Number ).Select( s => new { s.Court.Number, s.Start, s.End, Slots = s.Slots.Count } ).ToList() } ).SingleAsync();
		var audit = await db.BookingAudits.AsNoTracking().Where( a => a.BookingId == booking.Id ).OrderByDescending( a => a.Id ).FirstOrDefaultAsync();
		Check( slice is { Courts: [ 960, 961, 962 ], Start: 780, End: 900 } && done.Problem is null && done.Message == "Released Court 960 1pm-1:30pm; Court 962 2pm-3pm."
			&& after.Start == new TimeOnly( 13, 0 ) && after.End == new TimeOnly( 15, 0 ) && after.Segments.Count == 2
			&& after.Segments[ 0 ] is { Number: 960, Slots: 3 } && after.Segments[ 0 ].Start == new TimeOnly( 13, 30 )
			&& after.Segments[ 1 ] is { Number: 961, Slots: 4 } && audit?.Reason == "Released part of the reservation: Low turnout" && audit.ReducesCharge,
			$"Release shortens a court from its top, drops an edge court, frees their slots and writes one audit row with the reason. {done.Problem}{done.Message} {string.Join( " | ", after.Segments )} {audit?.Reason}" );
	}
	finally
	{
		db.ChangeTracker.Clear();
		await db.BookingAudits.Where( a => a.BookingId == booking.Id ).ExecuteDeleteAsync();
		await db.BookingSlots.Where( s => s.BookingSegment.BookingId == booking.Id ).ExecuteDeleteAsync();
		await db.BookingSegments.Where( s => s.BookingId == booking.Id ).ExecuteDeleteAsync();
		await db.Bookings.Where( b => b.Id == booking.Id ).ExecuteDeleteAsync();
		await db.Courts.Where( c => c.Number >= 960 && c.Number <= 962 ).ExecuteDeleteAsync();
	}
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
	HoursRow Weekly( DayOfWeek day, int hour, string? label = null, string? key = null ) => new()
	{
		Days = [ day ], Label = label, Key = key, Cells = [ new() { LevelKey = "L1", Times = [ new() { Start = new( hour, 0 ), End = new( hour + 1, 0 ) } ] } ]
	};
	var twoDays = new SiteProgram { Site = site, Slug = "auto-schedule-two-days", Name = "Two Days Demo", Active = true, Levels = program.Levels,
		Schedules = [ openSeason.Schedules[ 0 ] with { Hours = [ Weekly( DayOfWeek.Tuesday, 19 ), Weekly( DayOfWeek.Thursday, 19 ),
			Weekly( DayOfWeek.Saturday, 14, "Match Play", "D9" ) ] } ] };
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
	var openSeed = Hold( tuesday, quickstartCourt, new( 17, 30 ), new( 19, 0 ) );
	openSeed.Type = BookingType.Program;
	openSeed.SiteProgram = openSeason;
	openSeed.ProgramName = openSeason.Name;
	openSeed.Series = new BookingSeries { Site = site, SiteProgram = openSeason, ProgramName = openSeason.Name, Type = BookingType.Program,
		Weekdays = RateDays.Tuesday, FirstDate = tuesday, LastDate = tuesday.AddDays( 7 ), Start = openSeed.Start, End = openSeed.End, CreatedAt = now, CreatedBy = "import" };
	var oneOff = Hold( tuesday.AddDays( 7 ), court, new( 18, 0 ), new( 19, 30 ) );
	oneOff.Series = openSeed.Series;
	var twoSessions = new SiteProgram { Site = site, Slug = "auto-schedule-two-sessions", Name = "Two Sessions Demo", Active = true, Levels = program.Levels,
		Schedules = [ schedule with { Name = "Default Schedule", Hours = [ Weekly( DayOfWeek.Thursday, 7 ) ], Sessions = [
			new() { Name = "Early", Ranges = [ new() { First = first, Last = blocked } ] },
			new() { Name = "Late", Ranges = [ new() { First = laterBlock, Last = excluded } ] } ] } ] };
	Booking Linked( Booking booking, SiteProgram linkedTo )
	{
		booking.Type = BookingType.Program;
		booking.SiteProgram = linkedTo;
		booking.ProgramName = linkedTo.Name;
		booking.ProgramScheduleKey = schedule.Key;
		return booking;
	}
	var earlySeed = Linked( Hold( blocked, quickstartCourt, new( 7, 0 ), new( 8, 0 ) ), twoSessions );
	var nested = new SiteProgram { Site = site, Slug = "auto-schedule-nested", Name = "Nested Demo", Active = true, Levels = juniors.Levels,
		Schedules = [ twoSessions.Schedules[ 0 ] with { Hours = juniors.Schedules[ 0 ].Hours, Sessions = [
			new() { Name = "Past", Ranges = [ new() { First = new( 2026, 11, 5 ), Last = new( 2026, 11, 26 ) } ] }, .. twoSessions.Schedules[ 0 ].Sessions ] } ] };
	var finished = new SiteProgram { Site = site, Slug = "auto-schedule-finished", Name = "Finished Demo", Active = true, Levels = program.Levels,
		Schedules = [ twoSessions.Schedules[ 0 ] with { Sessions = [ nested.Schedules[ 0 ].Sessions[ 0 ] ] } ] };
	db.AddRange( program, defaultProgram, juniors, quickstart, gapped, twoDays, twoSessions, nested, finished, otherCourt, hold, imported, importedPair, quickstartHold, openSeed, oneOff, earlySeed );
	await SaveFixtureAsync( db );

	var bookingChoices = ( await BookingDialog.LoadAsync( db, site, first, now ) ).Programs.SelectMany( g => g.Items ).ToList();
	Check( bookingChoices.Where( c => c.ProgramId == juniors.Id && c.ScheduleKey == schedule.Key && c.Schedule is null ).Select( c => c.Level ).SequenceEqual( [ "Beginner", "Advanced" ] )
		&& bookingChoices.Count( c => c.ProgramId == juniors.Id ) == 2
		&& bookingChoices.Single( c => c.ProgramId == defaultProgram.Id ).Level is null,
		"The booking picker lists only scheduled levels for a multi-level program and the program name for a single level." );
	var parentClass = new BookingSave.Input( "2026-12-03", 570, 660, "Program", [ new( 570, [ otherCourt.Number ] ) ], [], false, null, juniors.Name,
		null, null, null, false, ProgramId: juniors.Id );
	var parentResult = await BookingSave.SaveAsync( db, Mail.Outbox, site, parentClass, "verify", now, true );
	Check( parentResult.Problem?.Message == "Choose a level for this program.", "A new linked booking must choose a level for a multi-level program." );

	using var client = new HttpClient { BaseAddress = new Uri( address ) };
	const string path = "/admin/indoor/programs";
	const string deleteFirst = "Schedule Session can only schedule from today forward when this class has no future bookings.";
	static IEnumerable<(JsonElement Data, string Label, bool Disabled)> ScheduleChoices( string html ) =>
		Regex.Matches( html, "<button\\b[^>]*data-dialog-data=\"([^\"]+)\"[^>]*>.*?<span data-menu-label>([^<]+)</span>.*?\\s*</button>" ).Select( match =>
			( JsonSerializer.Deserialize<JsonElement>( WebUtility.HtmlDecode( match.Groups[ 1 ].Value ) ),
				WebUtility.HtmlDecode( match.Groups[ 2 ].Value ), Regex.IsMatch( match.Value, @"\sdisabled(?:=|\s|>)" ) ) );
	static string Row( string html, string name ) => Regex.Match( html, $"""<tr [^>]*data-name="{name}">.*?</tr>""", RegexOptions.Singleline ).Value;
	var index = await client.GetStringAsync( path );
	Check( index.Contains( "aria-controls=\"program-auto-court-list\"" ) && index.Contains( "aria-multiselectable=\"true\" data-auto-court-list" )
		&& index.Contains( $"aria-selected=\"false\" data-auto-court=\"{court.Number}\"" ) && index.Contains( $"aria-selected=\"false\" data-auto-court=\"{otherCourt.Number}\"" )
		&& index.Contains( "aria-controls=\"program-auto-day-list\"" ) && !index.Contains( "data-auto-session " ) && !index.Contains( "Checking booking data" ),
		"Schedule Session renders a Day picker beside active courts as initially unselected options, with no session picker." );
	var choices = ScheduleChoices( index ).ToList();
	Check( ScheduleChoices( Row( index, "Auto Schedule Demo" ) ).Select( c => c.Label ).SequenceEqual( [ "Schedule Thursdays Session", "Schedule Drop-in dates Session" ] )
		&& ScheduleChoices( Row( index, "Junior Demo" ) ).Select( c => c.Label ).SequenceEqual( [ "Beginner", "Advanced" ] )
		&& Row( index, "Junior Demo" ).Contains( "<span data-menu-label>Schedule Session</span>" ),
		"Each schedule gets its own Schedule Session item, which opens the scheduler itself with one session and one level." );
	var nestedRow = Row( index, "Nested Demo" );
	Check( ScheduleChoices( nestedRow ).Select( c => ( c.Label, c.Data.GetProperty( "session" ).GetInt32() ) ).SequenceEqual( [ ( "Beginner", 1 ), ( "Advanced", 1 ), ( "Beginner", 2 ), ( "Advanced", 2 ) ] )
		&& nestedRow.Contains( "<span data-menu-label>Early</span>" ) && !nestedRow.Contains( "Dec 3-10" )
		&& Regex.IsMatch( nestedRow, """<button type="button" class="dropdown-item" disabled>\s*<span class="admin-menu-text"><span data-menu-label>Past \(Complete\)</span></span>\s*</button>""" )
		&& ScheduleChoices( nestedRow ).First().Data.GetProperty( "title" ).GetString() == "Early / Beginner",
		"Several sessions and levels nest a level flyout under each upcoming session, named without dates, and a past session stays disabled as Complete." );
	var finishedRow = Row( index, "Finished Demo" );
	Check( !ScheduleChoices( finishedRow ).Any() && Regex.IsMatch( finishedRow, """data-submenu-toggle [^>]*disabled[^>]*>.*?<span data-menu-label>Schedule Session \(Complete\)</span>""" ),
		"A schedule whose sessions are all past is a disabled Schedule Session (Complete)." );
	Check( ScheduleChoices( Row( index, "Two Sessions Demo" ) ).Select( c => ( c.Label, c.Data.GetProperty( "session" ).GetInt32() ) ).SequenceEqual( [ ( "Early", 0 ), ( "Late", 1 ) ] ),
		"A session with one level opens the scheduler itself." );
	Check( ScheduleChoices( Row( index, "Quickstart Demo" ) ).Select( c => ( c.Label, c.Disabled ) ).SequenceEqual( [ ( "Schedule Session", false ) ] ),
		"Quickstart uses one scheduling choice for both levels." );
	var gappedRow = Regex.Match( index, """<tr [^>]*data-name="Gapped Demo">.*?</tr>\s*<tr [^>]*data-row-follows[^>]*>.*?</tr>""", RegexOptions.Singleline ).Value;
	const string quarterWarning = "Contact support for more information.";
	Check( gappedRow.Contains( "<td colspan=\"4\">" ) && Regex.Matches( gappedRow, Regex.Escape( quarterWarning ) ).Count == 1
		&& ScheduleChoices( gappedRow ).Select( c => ( c.Label, c.Disabled ) ).SequenceEqual( [ ( "Quickstart I", true ), ( "Quickstart II", true ) ] ),
		"Unaligned classes with a gap have one full-width warning and remain disabled." );
	var programChoices = choices.Where( c => c.Data.GetProperty( "programId" ).GetInt32() == program.Id ).ToList();
	Check( !Row( index, "Auto Schedule Demo" ).Contains( "(Complete)" ) && !index.Contains( "(Remaining)" )
		&& programChoices.Select( c => c.Data.GetProperty( "title" ).GetString() ).SequenceEqual( [ "Thursdays / December", "Drop-in dates" ] )
		&& programChoices[ 0 ].Data.GetProperty( "session" ).GetInt32() == 0 && programChoices[ 1 ].Data.GetProperty( "session" ).ValueKind == JsonValueKind.Null
		&& programChoices[ 0 ].Data.GetProperty( "first" ).ValueKind == JsonValueKind.Null && programChoices[ 1 ].Data.GetProperty( "first" ).GetString() == "2026-12-03"
		&& choices.Single( c => c.Data.GetProperty( "programId" ).GetInt32() == defaultProgram.Id ).Label == "Schedule Session"
		&& choices.Where( c => c.Data.GetProperty( "programId" ).GetInt32() == twoDays.Id ).Select( c => c.Label ).SequenceEqual( [ "Weekly Classes", "Match Play" ] ),
		"The menu names each choice plainly, keeps a special day apart, passes the picked session, and defaults a date range to its first class." );
	Check( Regex.IsMatch( WebUtility.HtmlDecode( Row( index, "Default Demo" ) ), @">\s*All Seasons?\W+[A-Z][a-z]{2} \d{1,2}, \d{4} - " ) && !index.Contains( "No sessions" ),
		$"A schedule with no sessions reads All Season with the site's season dates. {Regex.Match( Row( index, "Default Demo" ), "All Season[^<]*" ).Value}" );
	Check( Row( index, "Auto Schedule Demo" ).Contains( "<div class=\"small text-body-secondary\">Skips Dec 24</div>" ) && !Row( index, "Default Demo" ).Contains( "Skips" ),
		"The Sessions column lists every session's skips as a muted line under the dates." );

	async Task<string> AvailabilityAsync( int id, string level = "L1", string key = "S2", string range = "&session=0" ) =>
		await client.GetStringAsync( $"{path}?handler=ScheduleAvailability&programId={id}&scheduleKey={key}&levelKey={level}{range}" );
	async Task<List<(string Key, int? Session, string Level, string[] Bookings)>> BookedAsync( int id ) =>
		[ .. JsonSerializer.Deserialize<JsonElement>( await client.GetStringAsync( $"{path}?handler=ScheduleBooked&programId={id}" ) ).EnumerateArray().Select( b => (
			b.GetProperty( "scheduleKey" ).GetString()!, b.GetProperty( "session" ).ValueKind == JsonValueKind.Null ? null : (int?)b.GetProperty( "session" ).GetInt32(),
			b.GetProperty( "levelKey" ).GetString()!, b.GetProperty( "bookings" ).EnumerateArray().Select( s => s.GetString()! ).ToArray() ) ) ];
	Check( await BookedAsync( juniors.Id ) is [ ( "S2", 0, "L1", [ "Thu, Dec 3, 2026, 9:30am-11am, Court 902" ] ) ]
		&& index.Contains( deleteFirst ) && index.Contains( "Book the class by hand on the Courts page" ),
		"The menu's booked check lists a level's future bookings, and the page holds the callout that explains them." );
	var lateSession = await AvailabilityAsync( twoSessions.Id, range: "&session=1" );
	Check( lateSession.Contains( "Full Schedule for Thursday, December 17, 2026" ) && !lateSession.Contains( deleteFirst )
		&& await BookedAsync( twoSessions.Id ) is [ ( "S2", 0, "L1", [ "Thu, Dec 10, 2026, 7am-8am, Court 903" ] ) ],
		"A booking before a session's first date doesn't block it, but blocks the earlier session it falls in." );
	await BookingSave.DeleteAsync( db, site, earlySeed.Id, BookingRepeat.Scope.One, "verify", now, true );
	db.Bookings.Add( Linked( Hold( laterBlock, quickstartCourt, new( 7, 0 ), new( 8, 0 ) ), twoSessions ) );
	await SaveFixtureAsync( db );
	Check( ( await BookedAsync( twoSessions.Id ) ).Select( b => ( b.Session, b.Bookings.Single() ) ).SequenceEqual( [ ( 0, "Thu, Dec 17, 2026, 7am-8am, Court 903" ), ( 1, "Thu, Dec 17, 2026, 7am-8am, Court 903" ) ] )
		&& await RefusalAsync( twoSessions.Id ) is { } lateRefusal && lateRefusal.StartsWith( deleteFirst ) && lateRefusal.Contains( "starting Thu, Dec 17, 2026" ),
		"A booking after the session's end still blocks it, in the menu and on save." );
	var advancedPreview = await AvailabilityAsync( juniors.Id, "L2" );
	Check( advancedPreview.Contains( "Full Schedule for Thursday, December 3, 2026 (First Class)" ) && advancedPreview.Contains( "data-auto-grid=" )
		&& advancedPreview.Contains( "data-auto-slot-preview=\"4-660-720\"" ) && advancedPreview.Contains( "<strong>Dates:</strong> Dec 3-24" ) && advancedPreview.Contains( "Skips Dec 24" )
		&& Regex.IsMatch( advancedPreview, """<tr data-auto-hours-slot="4-660-720" tabindex="0">\s*<td><svg[^>]*>.*?</svg>Thursday</td>\s*<td>\s*<div>11:00am-12:00pm</div>""" ) && advancedPreview.Contains( "3 classes to be scheduled." )
		&& !advancedPreview.Contains( "<th scope=\"col\">Session</th>" ),
		"An unbooked level shows its dates, its Day and Hours, and a preview of each day's first class." );
	var openRange = await AvailabilityAsync( program.Id, key: "S3", range: "&first=2026-12-04&last=2026-12-11" );
	Check( openRange.Contains( "Full Schedule for Thursday, December 10, 2026" ), "A schedule without sessions previews the first class within From and Through." );
	Check( ( await BookedAsync( quickstart.Id ) ).Count == 1, "Quickstart's imported block refuses its session too." );
	var courtClosed = Hold( first, otherCourt );
	courtClosed.Type = BookingType.Closed;
	db.Bookings.Add( courtClosed );
	await SaveFixtureAsync( db );
	var blockedCourts = WebUtility.HtmlDecode( await AvailabilityAsync( program.Id ) );
	Check( blockedCourts.Contains( $"\"{otherCourt.Number}\":\"closed\"" ) && blockedCourts.Contains( $"\"{quickstartCourt.Number}\":\"booked\"" )
		&& !blockedCourts.Contains( $"\"{court.Number}\":" ) && Regex.IsMatch( blockedCourts, @"""classes"":\[\{""start"":\d+,""end"":\d+,""times"":""[^""]+"",""key"":""4-570-660""\}" ),
		"The Courts picker refuses a court another booking holds, or a Closed booking closes, at the day's first class, leaves later dates to the save, and passes the first class times for pending chips." );

	async Task<JsonElement> PostScheduleAsync( string key, DateOnly? from, DateOnly? through, bool confirmed, int? programId, string level, string? special, int[]? selectedCourts,
		Dictionary<DayOfWeek, int[]>? byDay = null, object[]? bySlot = null, int session = 0 )
	{
		var html = await client.GetStringAsync( path );
		var token = Regex.Match( html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"" );
		var courts = byDay ?? Enum.GetValues<DayOfWeek>().ToDictionary( d => d, _ => selectedCourts ?? [ court.Number, otherCourt.Number ] );
		using var request = new HttpRequestMessage( HttpMethod.Post, path + "?handler=AutoSchedule" )
		{
			Content = JsonContent.Create( new { programId = programId ?? program.Id, scheduleKey = key, levelKey = level, specialKey = special, session = from is null ? session : (int?)null,
				courts = bySlot ?? [ .. courts.Select( c => (object)new { day = (int)c.Key, courts = c.Value } ) ], first = from, last = through, confirmed } )
		};
		request.Headers.Add( "RequestVerificationToken", WebUtility.HtmlDecode( token.Groups[ 1 ].Value ) );
		using var response = await client.SendAsync( request );
		var body = await response.Content.ReadAsStringAsync();
		Check( response.IsSuccessStatusCode, $"Schedule Session response: {response.StatusCode} {body}" );
		return JsonSerializer.Deserialize<JsonElement>( body );
	}
	async Task<JsonElement> ScheduleAsync( string key = "S2", DateOnly? from = null, DateOnly? through = null, bool confirmed = false, int? programId = null,
		string level = "L1", int[]? selectedCourts = null, string? special = null )
	{
		var result = await PostScheduleAsync( key, from, through, confirmed, programId, level, special, selectedCourts );
		Check( result.GetProperty( "error" ).ValueKind == JsonValueKind.Null, $"Schedule Session failed: {result}" );
		return result;
	}
	async Task<string?> RefusalAsync( int programId, string key = "S2", DateOnly? from = null, DateOnly? through = null, string level = "L1" ) =>
		( await PostScheduleAsync( key, from, through, true, programId, level, null, null ) ).GetProperty( "error" ).GetString();
	string[] Dates( JsonElement result ) => [ .. result.GetProperty( "conflicts" ).EnumerateArray().Select( c => c.GetProperty( "date" ).GetString()! ) ];

	var closedRefusal = ( await PostScheduleAsync( "S2", null, null, false, program.Id, "L1", null, [ otherCourt.Number, court.Number ] ) ).GetProperty( "error" ).GetString();
	Check( closedRefusal == $"Court {otherCourt.Number} can't take the first Thursday class, Thu, Dec 3: closed. Choose other courts for Thursday."
		&& !await db.Bookings.AnyAsync( b => b.SiteProgramId == program.Id ), $"Saving refuses a court that can't take the day's first class. {closedRefusal}" );
	db.Bookings.Remove( courtClosed );
	await SaveFixtureAsync( db );

	var initial = await ScheduleAsync( selectedCourts: [ otherCourt.Number, court.Number ] );
	var conflict = initial.GetProperty( "conflicts" ).EnumerateArray().Single();
	Check( initial.GetProperty( "booked" ).GetInt32() == 0 && initial.GetProperty( "requiresConfirmation" ).GetBoolean()
		&& conflict.GetProperty( "date" ).GetString() == "2026-12-10" && conflict.GetProperty( "reason" ).GetString()!.Contains( "Court 900" ),
		"The conflict is listed before booking the rest, and the session skip is left out." );
	Check( !await db.Bookings.AnyAsync( b => b.SiteProgramId == program.Id ) && !await db.BookingSeries.AnyAsync( s => s.SiteProgramId == program.Id ),
		"Reviewing conflicts leaves no bookings or series behind." );
	var newHold = Hold( laterBlock );
	db.Bookings.Add( newHold );
	await SaveFixtureAsync( db );
	var confirmed = await ScheduleAsync( confirmed: true );
	var run = await db.BookingSeries.AsNoTracking().SingleAsync( s => s.SiteProgramId == program.Id );
	Check( confirmed.GetProperty( "booked" ).GetInt32() == 1 && !confirmed.GetProperty( "requiresConfirmation" ).GetBoolean()
		&& Dates( confirmed ).SequenceEqual( [ "2026-12-10", "2026-12-17" ] ) && run.FirstDate == first && run.LastDate == first,
		"Book the Rest checks again, books the free date and lists both conflicts to book by hand." );
	Check( await RefusalAsync( program.Id ) is { } refusal && refusal.StartsWith( deleteFirst ) && await db.Bookings.CountAsync( b => b.SiteProgramId == program.Id ) == 1,
		"A second Schedule Session for the same class and session is refused." );
	await BookingSave.DeleteAsync( db, site, ( await db.Bookings.SingleAsync( b => b.SeriesId == run.Id ) ).Id, BookingRepeat.Scope.Following, "verify", now, true );
	await BookingSave.DeleteAsync( db, site, newHold.Id, BookingRepeat.Scope.One, "verify", now, true );
	await BookingSave.DeleteAsync( db, site, hold.Id, BookingRepeat.Scope.One, "verify", now, true );
	var rerun = await ScheduleAsync();
	run = await db.BookingSeries.AsNoTracking().SingleAsync( s => s.SiteProgramId == program.Id );
	var rows = await db.Bookings.AsNoTracking().Include( b => b.Segments ).Where( b => b.SiteProgramId == program.Id ).OrderBy( b => b.Date ).ToListAsync();
	Check( rerun.GetProperty( "booked" ).GetInt32() == 3 && rerun.GetProperty( "conflicts" ).GetArrayLength() == 0
		&& rows.Select( b => b.Date ).SequenceEqual( [ first, blocked, laterBlock ] )
		&& rows.All( b => b.SeriesId == run.Id && b.Segments.Count == 2 && b.ProgramScheduleKey == schedule.Key ),
		"After its bookings are deleted, the session books every date but the skip in one series on the chosen courts." );
	var edit = new BookingSave.Input( "2026-12-03", 570, 660, "Program", [ new( 570, [ court.Number, otherCourt.Number ] ) ], [], false, null, program.Name,
		null, null, "Series update", true, BookingId: rows[ 0 ].Id, Scope: "following", ProgramId: program.Id, ScheduleKey: schedule.Key );
	var edited = await BookingSave.SaveAsync( db, Mail.Outbox, site, edit, "verify", now, true );
	var updated = await db.Bookings.AsNoTracking().CountAsync( b => b.SeriesId == run.Id && b.Notes == "Series update" );
	Check( edited.Saved?.Following == 2 && updated == 3, $"Edit This and All That Follow reaches every scheduled date. Updated {updated}: {JsonSerializer.Serialize( edited )}" );

	var closure = new SiteException { Site = site, FirstDate = excluded, LastDate = excluded, Kind = SiteExceptionKind.Closed };
	db.SiteExceptions.Add( closure );
	await db.SaveChangesAsync();
	var allBlocked = await PostScheduleAsync( "S3", excluded, excluded, true, null, "L1", null, null );
	Check( allBlocked.GetProperty( "error" ).GetString() == $"Court {court.Number} can't take the first Thursday class, Thu, Dec 24: closed. Choose other courts for Thursday."
		&& !await db.BookingSeries.AnyAsync( s => s.SiteProgramId == program.Id && s.ProgramScheduleKey == "S3" ),
		"From and Through act as one session, and a site closure on its first class refuses every court." );
	db.SiteExceptions.Remove( closure );
	await db.SaveChangesAsync();
	var dropIn = await ScheduleAsync( "S3", excluded, excluded, selectedCourts: [ otherCourt.Number ] );
	Check( dropIn.GetProperty( "booked" ).GetInt32() == 1 && await db.Bookings.AnyAsync( b => b.SiteProgramId == program.Id && b.ProgramScheduleKey == "S3" && b.Date == excluded
		&& b.Segments.Count == 1 && b.Segments.Any( s => s.Court.Number == otherCourt.Number ) ),
		"A cleared closure lets the same From and Through book." );

	var advanced = await ScheduleAsync( programId: juniors.Id, level: "L2", selectedCourts: [ otherCourt.Number ] );
	Check( advanced.GetProperty( "booked" ).GetInt32() == 3 && await db.Bookings.CountAsync( b => b.SiteProgramId == juniors.Id && b.ProgramLevelKey == "L2" ) == 3
		&& await db.Bookings.CountAsync( b => b.SiteProgramId == juniors.Id && b.ProgramLevelKey == "L1" ) == 1, "Scheduling a level only books that level's dates." );
	Check( await RefusalAsync( juniors.Id ) is { } juniorsRefusal && juniorsRefusal.StartsWith( deleteFirst ), "The imported booking refuses its level's session." );
	var importedSeries = imported.SeriesId;
	await BookingSave.DeleteAsync( db, site, imported.Id, BookingRepeat.Scope.One, "verify", now, true );
	var beginner = await ScheduleAsync( programId: juniors.Id, selectedCourts: [ importCourt.Number ] );
	Check( beginner.GetProperty( "booked" ).GetInt32() == 3 && !await db.BookingSeries.AnyAsync( s => s.Id == importedSeries )
		&& !await db.Bookings.AnyAsync( b => b.SiteProgramId == juniors.Id && b.Date == excluded ),
		"Deleting the imported booking lets its level schedule, in a new series without the session skip." );

	var overlapDate = excluded.AddDays( 7 );
	var overlap = await ScheduleAsync( from: overlapDate, through: overlapDate, programId: defaultProgram.Id );
	Check( overlap.GetProperty( "requiresConfirmation" ).GetBoolean() && overlap.GetProperty( "conflicts" ).EnumerateArray().Single().GetProperty( "reason" ).GetString()!.Contains( "in this run" )
		&& !await db.Bookings.AnyAsync( b => b.SiteProgramId == defaultProgram.Id ), "Two class times in the same run cannot both hold the same court slot, even in the preview." );
	var overlapConfirmed = await ScheduleAsync( from: overlapDate, through: overlapDate, confirmed: true, programId: defaultProgram.Id );
	Check( overlapConfirmed.GetProperty( "booked" ).GetInt32() == 1 && Dates( overlapConfirmed ).Length == 1, "Book the Rest books the first class time and lists the other." );

	await BookingSave.DeleteAsync( db, site, importedPair.Id, BookingRepeat.Scope.One, "verify", now, true );
	var pair = await ScheduleAsync( programId: quickstart.Id, selectedCourts: [ quickstartCourt.Number ] );
	Check( pair.GetProperty( "requiresConfirmation" ).GetBoolean() && Dates( pair ).SequenceEqual( [ "2026-12-10" ] )
		&& !await db.Bookings.AnyAsync( b => b.SiteProgramId == quickstart.Id ), "A conflict blocks the Quickstart pair until Book the Rest." );
	var confirmedPair = await ScheduleAsync( programId: quickstart.Id, selectedCourts: [ quickstartCourt.Number ], confirmed: true );
	var pairedBookings = await db.Bookings.AsNoTracking().Include( b => b.Series ).Include( b => b.Segments ).Where( b => b.SiteProgramId == quickstart.Id ).ToListAsync();
	Check( confirmedPair.GetProperty( "booked" ).GetInt32() == 2 && pairedBookings.Count == 2 && pairedBookings.Select( b => b.SeriesId ).Distinct().Count() == 1
		&& pairedBookings.All( b => b.Start == new TimeOnly( 9, 0 ) && b.End == new TimeOnly( 10, 30 ) && b.ProgramLevelKey == "L1"
			&& b.CourtDisplay == "Quickstart II 9:45am-10:30am" && b.Series!.CourtDisplay == b.CourtDisplay && b.Segments.Count == 1 ),
		"Quickstart saves one 90-minute booking per free date, with an automatic Court Display line." );
	const string reportUrl = "/rtc/admin/club/reports/program-courts";
	static string ProgramSection( string html, int programId ) =>
		Regex.Match( html, $"""<section [^>]*aria-labelledby="court-program-{programId}">[\s\S]*?</section>""" ).Value;

	var report = await client.GetStringAsync( reportUrl );
	var quickstartReport = ProgramSection( report, quickstart.Id );
	var quickstartOverview = quickstartReport.Split( "<tfoot", 2 )[ 0 ];
	Check( quickstartOverview.Contains( "<th scope=\"col\">Quickstart I</th>" ) && quickstartOverview.Contains( "<th scope=\"col\">Quickstart II</th>" )
		&& Regex.Matches( quickstartOverview, $@"\bCourt\s+{quickstartCourt.Number}\b" ).Count == 2
		&& quickstartOverview.Contains( "/rtc/courts/indoor?date=2026-12-03" ) && quickstartOverview.Contains( "#admin-i-warning" )
		&& !quickstartReport.Contains( "/rtc/courts/indoor?date=2026-12-17" )
		&& Regex.IsMatch( quickstartReport, @"<tfoot[^>]*>\s*<tr[^>]*>\s*<td colspan=""3""[\s\S]*?Court Exceptions[\s\S]*?#admin-i-chevron[\s\S]*?1 missing date[\s\S]*?/rtc/courts/indoor\?date=2026-12-10" )
		&& quickstartReport.Contains( $"aria-controls=\"court-exceptions-{quickstart.Id}-0\"" )
		&& quickstartReport.Contains( $"id=\"court-exceptions-{quickstart.Id}-0\" class=\"collapse\"" )
		&& !quickstartReport.Contains( "Show details" ),
		"Quickstart shows one day with both levels on the next court and lists only the missing conflict date in Court Exceptions." );
	var unscheduled = ProgramSection( report, nested.Id );
	Check( unscheduled.Contains( "admin-table admin-program-courts" ) && Regex.IsMatch( unscheduled, @">\s*Thu\s*</td>" )
		&& unscheduled.Contains( "9:30am-11am" ) && unscheduled.Contains( "11am-12pm" )
		&& Regex.Matches( unscheduled, """class="badge text-bg-danger" title="Not scheduled yet"><span aria-hidden="true">!</span>""" ).Count == 2 && !unscheduled.Contains( "<tfoot" ),
		"An indoor program with no assignments shows its weekly day and hours in the same grid, without an exceptions footer." );

	var manual = new BookingSave.Input( "2026-12-03", 720, 780, "Program", [ new( 720, [ quickstartCourt.Number ] ) ], [], false, null, gapped.Name,
		null, null, null, true, ProgramId: gapped.Id, ScheduleKey: schedule.Key, LevelKey: "L1" );
	var manualResult = await BookingSave.SaveAsync( db, Mail.Outbox, site, manual, "verify", now, true );
	Check( manualResult.Saved is not null && !( await client.GetStringAsync( path ) ).Contains( quarterWarning ),
		"A linked manual booking covering the first unaligned class removes the program warning." );

	var seasonEnd = new DateOnly( 2026, 12, 31 );
	Check( await RefusalAsync( openSeason.Id, from: tuesday, through: seasonEnd ) is { } seasonRefusal && seasonRefusal.StartsWith( deleteFirst ),
		"An unlinked booking of a one-schedule, one-level class refuses From and Through." );
	var seedSeries = openSeed.SeriesId;
	await BookingSave.DeleteAsync( db, site, openSeed.Id, BookingRepeat.Scope.One, "verify", now, true );
	var season = await ScheduleAsync( from: tuesday, through: seasonEnd, programId: openSeason.Id, selectedCourts: [ quickstartCourt.Number ] );
	Check( season.GetProperty( "booked" ).GetInt32() == 5 && await db.Bookings.CountAsync( b => b.SiteProgramId == openSeason.Id && b.SeriesId != seedSeries ) == 5
		&& await db.Bookings.AnyAsync( b => b.Id == oneOff.Id && b.SeriesId == seedSeries && b.Type == BookingType.PrivateLesson ),
		"A series date changed to a private lesson doesn't count as the class, and the rest of the season books in a new series." );

	var twoDayThrough = new DateOnly( 2026, 12, 10 );
	var missingDay = await PostScheduleAsync( "S2", tuesday, twoDayThrough, false, twoDays.Id, "L1", null, null, new() { [ DayOfWeek.Tuesday ] = [ importCourt.Number ] } );
	Check( missingDay.GetProperty( "error" ).GetString() == "Choose one or more active courts at this site for Thursday."
		&& !await db.Bookings.AnyAsync( b => b.SiteProgramId == twoDays.Id ), "Every day the classes meet needs its own courts." );
	var twoDayRun = await PostScheduleAsync( "S2", tuesday, twoDayThrough, false, twoDays.Id, "L1", null, null,
		new() { [ DayOfWeek.Tuesday ] = [ importCourt.Number ], [ DayOfWeek.Thursday ] = [ otherCourt.Number ] } );
	var twoDayRuns = await db.BookingSeries.AsNoTracking().Where( s => s.SiteProgramId == twoDays.Id ).OrderBy( s => s.FirstDate ).ToListAsync();
	var twoDayCourts = await db.Bookings.AsNoTracking().Where( b => b.SiteProgramId == twoDays.Id )
		.Select( b => new { b.Date, Courts = b.Segments.Select( s => s.Court.Number ).ToList() } ).ToListAsync();
	Check( twoDayRun.GetProperty( "booked" ).GetInt32() == 4 && twoDayRuns.Select( s => s.Weekdays ).SequenceEqual( [ RateDays.Tuesday, RateDays.Thursday ] )
		&& twoDayRuns.All( s => s.ProgramSpecialKey is null )
		&& twoDayCourts.All( b => b.Courts.SequenceEqual( [ b.Date.DayOfWeek == DayOfWeek.Tuesday ? importCourt.Number : otherCourt.Number ] ) ),
		"Each weekly time slot gets its own series on its day's courts, and the regular choice leaves the special day out." );
	var matchPlay = await ScheduleAsync( from: tuesday, through: new DateOnly( 2026, 12, 12 ), programId: twoDays.Id, special: "D9", selectedCourts: [ otherCourt.Number ] );
	var matchPlayDates = await db.Bookings.AsNoTracking().Where( b => b.SiteProgramId == twoDays.Id && b.ProgramSpecialKey == "D9"
		&& b.ProgramSpecial == "Match Play" && b.CourtDisplay == "Match Play" ).Select( b => b.Date ).ToListAsync();
	Check( matchPlay.GetProperty( "booked" ).GetInt32() == 2 && matchPlayDates.Count == 2 && matchPlayDates.All( d => d.DayOfWeek == DayOfWeek.Saturday ),
		"A special day schedules on its own, with its key and label." );
	var split = new SiteProgram { Site = site, Slug = "auto-schedule-split", Name = "Split Times Demo", Active = true, Levels = program.Levels,
		Schedules = [ schedule with { Name = "Default Schedule", Hours = [ Weekly( DayOfWeek.Thursday, 13 ), Weekly( DayOfWeek.Thursday, 15 ) ], Sessions = [
			new() { Name = "Early", Ranges = [ new() { First = first, Last = blocked } ] },
			new() { Name = "Late", Ranges = [ new() { First = laterBlock, Last = excluded } ] },
			new() { Name = "Last", Ranges = [ new() { First = excluded.AddDays( 7 ), Last = excluded.AddDays( 14 ) } ] } ] } ] };
	db.SitePrograms.Add( split );
	await SaveFixtureAsync( db );
	var splitPreview = WebUtility.HtmlDecode( await AvailabilityAsync( split.Id ) );
	Check( splitPreview.Contains( "data-auto-hours-slot=\"4-780-840\"" ) && splitPreview.Contains( "data-auto-hours-slot=\"4-900-960\"" )
		&& splitPreview.Contains( "\"name\":\"Thursday 1:00-2:00pm\"" ) && splitPreview.Contains( "\"name\":\"Thursday 3:00-4:00pm\"" ),
		$"Two class times on one day get their own rows and Day choices. {Regex.Match( splitPreview, "data-days=\"[^\"]*" ).Value}" );
	object SlotCourt( int start, int end, int number ) => new { day = (int)DayOfWeek.Thursday, start, end, courts = new[] { number } };
	var splitMissing = await PostScheduleAsync( "S2", null, null, false, split.Id, "L1", null, null, bySlot: [ SlotCourt( 780, 840, court.Number ) ] );
	Check( splitMissing.GetProperty( "error" ).GetString() == "Choose one or more active courts at this site for Thursday 3:00-4:00pm.",
		$"Every class time needs its own courts. {splitMissing}" );
	var splitRun = await PostScheduleAsync( "S2", null, null, false, split.Id, "L1", null, null,
		bySlot: [ SlotCourt( 780, 840, court.Number ), SlotCourt( 900, 960, otherCourt.Number ) ] );
	var splitCourts = await db.Bookings.AsNoTracking().Where( b => b.SiteProgramId == split.Id )
		.Select( b => new { b.Start, Courts = b.Segments.Select( s => s.Court.Number ).ToList() } ).ToListAsync();
	Check( splitRun.GetProperty( "booked" ).GetInt32() == 4 && splitCourts.Count == 4
		&& splitCourts.All( b => b.Courts.SequenceEqual( [ b.Start.Hour == 13 ? court.Number : otherCourt.Number ] ) ),
		$"Each class time on the same day books its own courts. {splitRun}" );
	var lateSplit = WebUtility.HtmlDecode( await AvailabilityAsync( split.Id, range: "&session=1" ) );
	Check( Regex.IsMatch( lateSplit, $"\"key\":\"4-780-840\".*?\"defaults\":\\[{court.Number}\\]" ) && Regex.IsMatch( lateSplit, $"\"key\":\"4-900-960\".*?\"defaults\":\\[{otherCourt.Number}\\]" ),
		"The next session starts each class time on the courts of the last earlier class at that day and time." );
	int[] bothCourts = [ .. new[] { court.Number, otherCourt.Number }.Order() ];
	object MoveSlot( int at ) => new { day = (int)DayOfWeek.Thursday, start = 780, end = 840, courts = new[] { court.Number }, moves = new[] { new { at, courts = bothCourts } } };
	var badMove = await PostScheduleAsync( "S2", null, null, true, split.Id, "L1", null, null, bySlot: [ MoveSlot( 845 ), SlotCourt( 900, 960, otherCourt.Number ) ], session: 1 );
	Check( badMove.GetProperty( "error" ).GetString() == "Each move for Thursday 1:00-2:00pm must start inside its class time, on the hour or half hour, after the move before it.",
		$"A move outside its class time is refused. {badMove}" );
	var moveRun = await PostScheduleAsync( "S2", null, null, true, split.Id, "L1", null, null, bySlot: [ MoveSlot( 810 ), SlotCourt( 900, 960, otherCourt.Number ) ], session: 1 );
	var moved = await db.Bookings.AsNoTracking().Where( b => b.SiteProgramId == split.Id && b.Date >= laterBlock && b.Date <= excluded && b.Start == new TimeOnly( 13, 0 ) )
		.Select( b => new { b.Id, Segments = b.Segments.OrderBy( s => s.Court.Number ).Select( s => new { s.Court.Number, s.Start, s.End } ).ToList() } ).ToListAsync();
	var movedEdit = moved.Count > 0 ? ( await BookingDialog.LoadBookingAsync( db, site, moved[ 0 ].Id, now, true ) )?.Booking?.Segments : null;
	Check( moveRun.GetProperty( "error" ).ValueKind == JsonValueKind.Null && moved.Count > 0 && moved.All( b => b.Segments.Count == 2
			&& b.Segments.Any( s => s.Number == court.Number && s.Start == new TimeOnly( 13, 0 ) && s.End == new TimeOnly( 14, 0 ) )
			&& b.Segments.Any( s => s.Number == otherCourt.Number && s.Start == new TimeOnly( 13, 30 ) && s.End == new TimeOnly( 14, 0 ) ) )
		&& movedEdit is { Count: 2 } && movedEdit[ 0 ].Start == 780 && movedEdit[ 0 ].Courts.SequenceEqual( [ court.Number ] )
		&& movedEdit[ 1 ].Start == 810 && movedEdit[ 1 ].Courts.SequenceEqual( bothCourts ),
		$"A class time with a move adds a court partway through as one booking, one segment per court, and edits back as the same moves. {moveRun}" );
	var movedDate = await db.Bookings.Where( b => b.Id == moved[ 0 ].Id ).Select( b => b.Date ).SingleAsync();
	var movedItems = ( await StaffBookings.ListAsync( db, site.Id, movedDate ) ).Where( i => i.BookingId == moved[ 0 ].Id ).ToList();
	var movedView = CourtSchedule.For( await CourtDay.LoadAsync( db, site, movedDate ), movedItems, null, staff: true );
	var adjacent = Math.Abs( court.Number - otherCourt.Number ) == 1;
	Check( movedItems.All( i => i.Who?.Contains( $"Court {otherCourt.Number} joins at {Availability.Short( 810 )}" ) == true )
		&& movedView!.Blocks.Count( b => b.Join is not null ) == ( adjacent ? 1 : 0 ),
		$"A court joining partway reads \"joins at\" and, beside the class's courts, draws as part of one chip. {string.Join( " | ", movedItems.Select( i => i.Who ) )}" );
	var lastSplit = WebUtility.HtmlDecode( await AvailabilityAsync( split.Id, range: "&session=2" ) );
	Check( lastSplit.Contains( $"\"key\":\"4-780-840\"" ) && Regex.IsMatch( lastSplit,
		$"\"key\":\"4-780-840\".*?\"defaults\":\\[{court.Number}\\],\"defaultMoves\":\\[\\{{\"at\":810,\"courts\":\\[{string.Join( ",", bothCourts )}\\]\\}}\\]" ),
		$"The next session carries the last class's moves. {Regex.Match( lastSplit, "data-days=\"[^\"]*" ).Value}" );
	var lateOnly = new ClassSlot { LevelKey = split.Levels[ 0 ].Key, Day = DayOfWeek.Thursday, Start = new( 15, 0 ) };
	split.Schedules = [ split.Schedules[ 0 ] with { Sessions = [ .. split.Schedules[ 0 ].Sessions.Select( ( s, i ) => i == 0 ? s : s with { NotHeld = [ lateOnly ] } ) ] } ];
	await SaveFixtureAsync( db );
	var notHeldPreview = WebUtility.HtmlDecode( await AvailabilityAsync( split.Id, range: "&session=2" ) );
	Check( notHeldPreview.Contains( "\"key\":\"4-780-840\"" ) && !notHeldPreview.Contains( "\"key\":\"4-900-960\"" ) && notHeldPreview.Contains( "Not held this session" ),
		$"Schedule Session leaves out a class the session doesn't hold and marks its row. {Regex.Match( notHeldPreview, "data-days=\"[^\"]*" ).Value}" );
	var notHeldLines = Rtc.Web.Pages.Programs.Sessions.NotHeldLines( split, split.Schedules[ 0 ], split.Schedules[ 0 ].Sessions[ 2 ] );
	Check( notHeldLines.Count == 1 && notHeldLines[ 0 ].EndsWith( "class on Thursday 3:00-4:00pm" ) && notHeldLines[ 0 ].StartsWith( "No " ),
		$"A class not held reads \"No ... class on Thursday 3:00-4:00pm\". {string.Join( " | ", notHeldLines )}" );
	var heldRows = HoursRow.Held( [ new HoursRow { Days = [ DayOfWeek.Monday, DayOfWeek.Thursday ], Cells = [ new() { LevelKey = lateOnly.LevelKey,
		Times = [ new() { Start = new( 15, 0 ), End = new( 16, 0 ) } ] } ] } ], split.Schedules[ 0 ].Sessions[ 2 ] ).ToList();
	Check( heldRows.Count == 2 && heldRows.Single( r => r.Days.SequenceEqual( [ DayOfWeek.Monday ] ) ).Cells[ 0 ].Times.Count == 1
		&& heldRows.Single( r => r.Days.SequenceEqual( [ DayOfWeek.Thursday ] ) ).Cells[ 0 ].Times.Count == 0,
		"Weekly hours split a shared row by day and drop only the class the session doesn't hold." );
	var splitSchedules = await client.GetStringAsync( $"/admin/indoor/programs/program/{split.Id}/schedules" );
	var stillBooked = await db.Bookings.CountAsync( b => b.SiteProgramId == split.Id && b.Date >= laterBlock && b.Date <= excluded && b.Start == new TimeOnly( 15, 0 ) && b.Date >= ClubTime.Today( TimeProvider.System ) );
	Check( stillBooked == 0 || splitSchedules.Contains( "still on the courts for classes a session no longer holds" ) && splitSchedules.Contains( "Cancel These Bookings" ),
		$"The Schedules step lists bookings left on a class a session no longer holds, with a way to cancel them. {stillBooked} booked." );
	var specialReport = ProgramSection( await client.GetStringAsync( reportUrl ), twoDays.Id );
	Check( Regex.IsMatch( specialReport, """<tr class="admin-group-row"><th colspan="2">Match Play</th></tr>\s*<tr>\s*<td class="fw-semibold">Sat</td>""" ),
		"A special day's full-width divider is followed by its weekday and class row." );
	var reportProgram = new SiteProgram { Site = site, Slug = "court-report-demo", Name = "Court Report Demo", Active = true,
		Levels = [ new() { Key = "L1", Name = "Default" } ], Schedules = [ new ProgramSchedule
		{
			Key = "S1", Name = "Default",
			Hours = [ new HoursRow { Days = [ DayOfWeek.Monday, DayOfWeek.Wednesday ],
				Cells = [ new() { LevelKey = "L1", Times = [ new() { Start = new( 14, 0 ), End = new( 15, 0 ) },
					new() { Start = new( 16, 0 ), End = new( 17, 0 ) } ] } ] } ],
			Sessions = [ new() { Name = "December", Ranges = [ new() { First = new( 2026, 12, 2 ), Last = new( 2026, 12, 21 ) } ] } ]
		} ] };
	db.SitePrograms.Add( reportProgram );
	foreach ( var day in new[] { 2, 7, 14, 16, 10, 15, 17 } )
	{
		var outside = day is 10 or 15 or 17;
		var hour = outside ? 18 : 16;
		var booking = Hold( new DateOnly( 2026, 12, day ), outside ? court : day < 14 ? quickstartCourt : otherCourt,
			new TimeOnly( hour, 0 ), new TimeOnly( hour + 1, 0 ) );
		booking.Type = BookingType.Program;
		booking.SiteProgram = reportProgram;
		booking.ProgramScheduleKey = "S1";
		db.Bookings.Add( booking );
	}
	await SaveFixtureAsync( db );
	var combinedReport = ProgramSection( await client.GetStringAsync( reportUrl ), reportProgram.Id ).Split( "<tfoot", 2 );
	Check( combinedReport.Length == 2 && combinedReport[ 0 ].Contains( "Mon/Wed" )
		&& Regex.Matches( combinedReport[ 0 ], "<tr>" ).Count == 2 && combinedReport[ 0 ].Contains( $"Court {quickstartCourt.Number}" )
		&& combinedReport[ 0 ].Contains( "date=2026-12-02" ) && !combinedReport[ 0 ].Contains( "date=2026-12-07" )
		&& combinedReport[ 1 ].Contains( "2 missing dates" ) && combinedReport[ 1 ].Contains( "date=2026-12-09" ) && combinedReport[ 1 ].Contains( "date=2026-12-21" )
		&& Regex.Matches( combinedReport[ 1 ], $@"\bCourt\s+{otherCourt.Number}\b" ).Count == 1
		&& combinedReport[ 1 ].Contains( "date=2026-12-14" ) && combinedReport[ 1 ].Contains( "date=2026-12-16" )
		&& combinedReport[ 0 ].Contains( "2pm-3pm" ) && combinedReport[ 0 ].Contains( "No court assigned" )
		&& !combinedReport[ 1 ].Contains( "2pm-3pm" ) && combinedReport[ 1 ].Contains( "No Match in Program's Weekly Hours" )
		&& combinedReport[ 1 ].Contains( "Tue, Thu Dec 10-Dec 17" ) && !combinedReport[ 1 ].Contains( "date=2026-12-15" ),
		"Matching weekdays share an overview row, entirely unassigned slots stay out of the footer, and off-grid bookings show a date range without links." );
	Console.WriteLine( "PASS: Schedule Session by level and session, refusals, conflicts to book by hand, special days, series per time slot and the court assignment report." );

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
	var programTimes = Rtc.Web.Pages.Programs.ClassTimes.For( named, named.Schedules[ 0 ], null, false, blocked.DayOfWeek, new Dictionary<string, string?>(), "" );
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
	var bookingPicker = ( await BookingDialog.LoadAsync( db, site, blocked, now ) ).Programs.SelectMany( g => g.Items );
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
		await SaveFixtureAsync( db );
		var csv = await client.GetStringAsync( $"/admin/club/reports/bookings?handler=Csv&location=indoor&period=day&date={selected.Date:yyyy-MM-dd}" );
		using var reader = new Microsoft.VisualBasic.FileIO.TextFieldParser( new StringReader( csv.TrimStart( '\uFEFF' ) ) );
		reader.SetDelimiters( "," );
		var headers = reader.ReadFields()!;
		Check( headers.SequenceEqual( [
			"Booking ID", "Site", "Date", "Start", "End", "Courts", "Type", "Group / Program / Instructor", "Status", "Booking Count",
			"Player", "Member / Guest", "Rate Type", "Court Rate", "Court Fee Pct", "Court Fee", "Visit Fee", "Guest Fee Waived", "Guest Fee", "Payment Method", "Guest Paid By",
			"Ball Machine Rentals", "Ball Machine Fee", "Ball Machine Charged To", "Ball Machine Payment Method", "Closure Reason", "Closure Change", "Desk Notes", "Booked By", "Booked On"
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
	await SaveFixtureAsync( db );
	var unpaid = await PaymentNeeded.ListAsync( db, booking.SiteId, booking.Date );
	Check( unpaid.Single( p => p.BookingId == booking.Id ).Id is null, "The machine remains outstanding after all guests have paid." );
	Check( await PaymentNeeded.SetMachineAsync( db, booking.Site.Code, booking.Id, PaymentMethod.Credit, "desk", "Desk (desk@example.test)", DateTime.Now ), "The desk can collect the machine payment separately." );
	var collected = await Export();
	Check( collected.Single( r => r["Player"] == "Guest 1" )["Ball Machine Payment Method"] == "Credit"
		&& collected.All( r => r["Payment Method"] == "Cash" ) && !( await PaymentNeeded.ListAsync( db, booking.SiteId, booking.Date ) ).Any( p => p.BookingId == booking.Id ),
		"The machine payment clears its alert and preserves every player's method." );
	member.IsMember = true;
	var waived = await Export();
	Check( waived.All( r => r["Ball Machine Fee"] == "0.00" ) && waived.Where( r => r["Member / Guest"] == "Guest" ).All( r => r["Court Fee"] == "12.00" ),
		"A No Charge member waives the machine fee for everyone while guests retain their court shares." );
	var treated = booking.Players.First( p => !p.IsMember );
	( treated.PaidBy, treated.PaidByMemberId ) = ( PaymentMethod.Charge, member.MemberId );
	var treat = await Export();
	Check( treat.Single( r => r["Guest Paid By"] != "" ) is var paidFor && paidFor["Player"] == treated.Name && paidFor["Payment Method"] == "Charge" && paidFor["Guest Paid By"] == member.Name,
		"The export names the member charged for a guest." );
	db.SiteExceptions.Add( new SiteException { SiteId = booking.SiteId, FirstDate = booking.Date, LastDate = booking.Date, Kind = SiteExceptionKind.Closed } );
	var closed = await Export();
	Check( closed.All( r => r["Status"] == "Cancelled by closure" && r["Ball Machine Rentals"] == "0"
		&& r["Court Fee"] == "0.00" && r["Guest Fee"] == "0.00" && r["Ball Machine Fee"] == "0.00" ), "A closure keeps the reservation details and removes all fees and rentals." );
	Console.WriteLine( "PASS: booking CSV fee allocation, court shares, closure status and rental counts." );
	var siteMember = await db.Members.Where( m => m.MergedIntoMemberId == null && m.Memberships.Any( s => s.SiteId == booking.SiteId ) ).FirstAsync();
	var lessonInput = new BookingSave.Input( "2026-12-11", 720, 780, "PrivateLesson", [ new( 720, [ 1 ] ) ],
		[ new( siteMember.Id, null, 0, null, false, null ), new( null, "Lesson Guest", 0, null, false, null ) ], false, null, null, "Tim", null, null, true );
	var lessonResult = await BookingSave.SaveAsync( db, Mail.Outbox, booking.Site, lessonInput, "desk", new DateTime( 2026, 12, 1 ), true );
	Check( lessonResult.Saved is not null, "Save a mixed private lesson: " + lessonResult.Problem?.Message );
	var lessonBooking = await db.Bookings.SingleAsync( b => b.Date == new DateOnly( 2026, 12, 11 ) && b.Instructor == "Tim" );
	var students = await Export( lessonBooking );
	Check( students.Single( r => r["Member / Guest"] == "Member" )["Payment Method"] == "Charge"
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
	var primary = new Member { Id = 100, FirstName = "Primary", LastName = "Member" };
	var dependent = new Member { Id = 101, FirstName = "Dependent", LastName = "Member", Email = "dependent@example.test", Phone = "555-0123" };
	var outside = new Member { Id = 102, FirstName = "Outdoor", LastName = "Only" };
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
			await db.Database.ExecuteSqlInterpolatedAsync( $"INSERT INTO Membership (MemberId, SiteId, MembershipDueId, NoCharge, CreatedAt, UpdatedAt) VALUES (3, 1, {due}, 0, '2026-12-01', '2026-12-01')" );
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
	Check( publicBookings.All( b => b.Display?.Contains( "Primary Member" ) != true && b.Display?.Contains( "Outdoor Only" ) != true ), "Public bookings never name a player." );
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
	var invalid = await BookingSave.SaveAsync( db, Mail.Outbox, site, input with { Players = [ new( 102, null, -1, null, false, null ) ] }, "verify@example.test", now, true );
	Check( invalid.Saved is null && !await db.Memberships.AnyAsync( m => m.MemberId == 102 && m.SiteId == 1 ), "A failed booking does not create the missing site row." );
	var saved = await BookingSave.SaveAsync( db, Mail.Outbox, site, input, "verify@example.test", now, true );
	Check( saved.Saved is not null, "Save an Outdoor-only member's Indoor booking: " + saved.Problem?.Message );
	var player = await db.BookingPlayers.SingleAsync( p => p.MemberId == 102 && p.Booking.Date == new DateOnly( 2026, 12, 1 ) );
	Check( !player.IsMember && player.GuestFeeCents == 1000, "Booking saves site-based guest status and fee." );
	Check( !await db.Memberships.AnyAsync( m => m.MemberId == 102 && m.SiteId == 1 ), "A successful guest booking does not create a membership." );
	var loaded = await BookingDialog.LoadBookingAsync( db, site, player.BookingId, now, true );
	Check( loaded!.Booking!.Players.Single().NoCharge == false, "Editing a booking uses No Charge at its own site." );
	site.GuestFeeCents = 1500;
	await db.SaveChangesAsync();
	var edited = await BookingSave.SaveAsync( db, Mail.Outbox, site, input with { BookingId = player.BookingId, Notes = "Unrelated edit" }, "verify@example.test", now, true );
	Check( edited.Saved is not null && player.GuestFeeCents == 1000, "Editing a guest booking preserves its fee snapshot after prices change." );
	var machine = input with { BookingId = player.BookingId, BallMachine = true, MachinePayment = "Credit" };
	var paid = await BookingSave.SaveAsync( db, Mail.Outbox, site, machine, "desk", now, true );
	Check( paid.Saved is not null && player.Booking.BallMachinePaidBy == PaymentMethod.Credit && player.PaidBy is null && player.Booking.BallMachineFeeCents == 500,
		"The booking dialog records the machine payment separately at the reserved price." );
	var mixed = machine with { Players = [ .. input.Players, new( 100, null, rate.Id, null, false, null ) ] };
	var withMember = await BookingSave.SaveAsync( db, Mail.Outbox, site, mixed, "desk", now, true );
	Check( withMember.Saved is not null && player.Booking.BallMachinePaidBy is null && player.Booking.MachineCharge( 500 ) == 0, "Adding a member removes the machine fee and ignores a stale payment control." );
	var alerts = ( await PaymentNeeded.ListAsync( db, site.Id, player.Booking.Date ) ).Where( p => p.BookingId == player.BookingId ).ToList();
	Check( alerts.Count == 1 && alerts[0].Id == player.Id, $"A mixed reservation should list only its guest; Payment Needed listed: {string.Join( ", ", alerts.Select( p => p.Name ) )}." );
	Check( await PaymentNeeded.SetAsync( db, site.Code, player.Id, PaymentMethod.Cash, "desk", "Desk (desk@example.test)", now )
		&& !( await PaymentNeeded.ListAsync( db, site.Id, player.Booking.Date ) ).Any( p => p.BookingId == player.BookingId ),
		"Collecting the guest's payment clears the reservation alert without collecting from the member." );
	var guestsAgain = await BookingSave.SaveAsync( db, Mail.Outbox, site, machine with { MachinePayment = null }, "desk", now, true );
	Check( guestsAgain.Saved is not null && player.Booking.BallMachinePaidBy is null && player.Booking.MachineCharge( 500 ) == 500, "Removing the member restores an unpaid guest rental." );
	Console.WriteLine( "PASS: booking saves preserve site guest status and historical fees." );
}

static void TeachesChecks()
{
	var options = new RtcOptions { Staff = [ new() { Email = "pro@example.test", Name = "Pro", Pro = "a-pro" }, new() { Email = "desk@example.test", Name = "Desk" } ] };
	Check( StaffPrincipal.Teaches( options, StaffPrincipal.Create( options.Staff[ 0 ] ) ) && !StaffPrincipal.Teaches( options, StaffPrincipal.Create( options.Staff[ 1 ] ) )
		&& !StaffPrincipal.Teaches( options, new ClaimsPrincipal( new ClaimsIdentity() ) ), "Only staff whose settings name a pro see Teaching Hours." );
	Console.WriteLine( "PASS: Teaching Hours is for pros." );
}

static async Task GuestPayerChecksAsync( RtcDbContext db )
{
	var site = await db.Sites.SingleAsync( s => s.Id == 1 );
	var rate = await db.CourtRates.SingleAsync( r => r.SiteId == 1 );
	var now = new DateTime( 2026, 12, 1, 12, 0, 0 );
	var date = new DateOnly( 2026, 12, 3 );
	BookingSave.PlayerInput Member( int id ) => new( id, null, rate.Id, null, false, null );
	BookingSave.PlayerInput Guest( string? paid, int? payer ) => new( 102, null, rate.Id, null, false, paid, payer );
	var input = new BookingSave.Input( "2026-12-03", 780, 840, null, [ new( 780, [ 1 ] ) ], [ Member( 100 ), Member( 101 ), Guest( null, null ) ], false, null, null, null, null, null, true );
	var saved = await BookingSave.SaveAsync( db, Mail.Outbox, site, input, "desk", now, true );
	Check( saved.Saved is not null, "Save a guest with two members: " + saved.Problem?.Message );
	var guest = await db.BookingPlayers.SingleAsync( p => p.MemberId == 102 && p.Booking.Date == date );
	var owed = ( await PaymentNeeded.ListAsync( db, site.Id, date ) ).Single( p => p.Id == guest.Id );
	Check( owed.Payers.Select( p => p.Id ).SequenceEqual( [ 100, 101 ] ) && owed.Payers[ 0 ].Name == "Primary Member", "Payment Needed offers each member on the booking as the payer." );

	Task<bool> PayAsync( PaymentMethod method, int? payer ) => PaymentNeeded.SetAsync( db, site.Code, guest.Id, method, "desk", "Desk (desk@example.test)", now, payer );
	Check( !await PayAsync( PaymentMethod.Charge, null ) && !await PayAsync( PaymentMethod.Charge, 103 ) && guest.PaidBy is null, "A charge needs a member on the same booking." );
	Check( await PayAsync( PaymentMethod.Charge, 100 ) && guest is { PaidBy: PaymentMethod.Charge, PaidByMemberId: 100 }
		&& !( await PaymentNeeded.ListAsync( db, site.Id, date ) ).Any( p => p.Id == guest.Id ), "Charging a member clears the guest's payment alert." );
	var audit = await db.BookingAudits.AsNoTracking().Where( a => a.BookingId == guest.BookingId ).OrderByDescending( a => a.Id ).FirstAsync();
	Check( BookingAuditReport.Lines( audit ).Single() == "Outdoor Only, Paid: none → Charge to Primary Member", "The audit names the member charged: " + string.Join( " | ", BookingAuditReport.Lines( audit ) ) );
	var editing = ( await BookingDialog.LoadBookingAsync( db, site, guest.BookingId, now, true ) )!.Booking!.Players.Single( p => p.Id == 102 );
	Check( editing is { Paid: "Charge", PayerId: 100 }, "Edit Booking opens with the payer." );

	async Task<BookingSave.Result> SaveAsync( params BookingSave.PlayerInput[] players ) =>
		await BookingSave.SaveAsync( db, Mail.Outbox, site, input with { BookingId = guest.BookingId, Players = players }, "desk", now, true );
	var cash = await SaveAsync( Member( 100 ), Member( 101 ), Guest( "Cash", 101 ) );
	Check( guest is { PaidBy: PaymentMethod.Cash, PaidByMemberId: 101 } && cash.Saved!.Facts.SelectMany( f => f.Lines ).Any( l => l.EndsWith( ", paid Cash by Dependent Member" ) ), "Booking Saved says which member paid cash." );
	async Task<BookingSave.Result> AskAsync( params BookingSave.PlayerInput[] players ) =>
		await BookingSave.SaveAsync( db, Mail.Outbox, site, input with { BookingId = guest.BookingId, Players = players, Confirmed = false }, "desk", now, true );
	const string changed = "Guest Payments Changed";
	Check( ( await AskAsync( Member( 100 ), Guest( "Cash", null ) ) ).Check?.Payments?.Single() == "Outdoor Only stays paid Cash, but Dependent Member will no longer show as the payer." && guest.PaidByMemberId == 101, "Taking off the payer of a cash payment asks first and saves nothing." );
	Check( ( await AskAsync( Member( 100 ), Member( 101 ), Guest( "Cash", 101 ) ) ).Check is null, "An edit that keeps the payer asks nothing about payments." );
	cash = await SaveAsync( Member( 100 ), Guest( "Cash", 101 ) );
	Check( cash.Saved!.Facts.Single( f => f.Label == changed ).Lines.Single() == "Outdoor Only is still paid Cash. Dependent Member no longer shows as the payer.", "Booking Updated repeats the payment change." );
	Check( guest is { PaidBy: PaymentMethod.Cash, PaidByMemberId: null }, "Cash stays collected when its payer leaves the booking." );
	await SaveAsync( Member( 100 ), Member( 101 ), Guest( "Charge", 101 ) );
	db.ChangeTracker.Clear();
	guest = await db.BookingPlayers.SingleAsync( p => p.Id == guest.Id );
	Check( ( await AskAsync( Member( 100 ), Guest( null, null ) ) ).Check?.Payments?.Single() == "Outdoor Only will be unpaid again. The charge to Dependent Member comes off."
		&& ( await AskAsync( Member( 100 ), Guest( "Charge", 100 ) ) ).Check?.Payments is null, "Taking off a charged member asks first, unless staff picked who pays instead." );
	await SaveAsync( Member( 100 ), Member( 101 ), Guest( "Charge", 101 ) );
	db.ChangeTracker.Clear();
	guest = await db.BookingPlayers.SingleAsync( p => p.Id == guest.Id );
	var owner = ( await MemberBookings.StatusAsync( db, site, 100, now ) )!;
	await db.Bookings.Where( b => b.Id == guest.BookingId ).ExecuteUpdateAsync( s => s.SetProperty( b => b.CreatedByMemberId, 100 ) );
	var online = await MemberBooking.SaveAsync( db, Mail.Outbox, null, site, input with { BookingId = guest.BookingId, Players = [ Member( 100 ), Guest( null, null ) ] }, new MemberBooking.Actor( owner, "primary@example.test", "Primary" ), now );
	Check( online.Problem?.Message.StartsWith( "Dependent Member is paying for a guest" ) == true, "A member can't take off a player who is paying for a guest: " + online.Problem?.Message );
	await db.Bookings.Where( b => b.Id == guest.BookingId ).ExecuteUpdateAsync( s => s.SetProperty( b => b.CreatedByMemberId, (int?)null ) );
	var charge = await SaveAsync( Member( 100 ), Guest( "Charge", 101 ) );
	Check( charge.Saved!.Facts.Single( f => f.Label == changed ).Lines.Single() == "Outdoor Only is unpaid again. The charge to Dependent Member came off.", "Booking Updated says the guest owes again." );
	Check( guest is { PaidBy: null, PaidByMemberId: null }, "A charge to a member who left the booking is owed again." );
	await SaveAsync( Member( 100 ) with { PaidBy = "Charge", PaidByMemberId = 101 }, Member( 101 ), Guest( null, 100 ) );
	Check( await db.BookingPlayers.AllAsync( p => p.BookingId != guest.BookingId || p.PaidBy == null && p.PaidByMemberId == null ), "Only a guest's payment takes a payer." );

	await SaveAsync( Member( 100 ), Member( 101 ), Guest( "Charge", 100 ) );
	var self = ( await MemberBookings.StatusAsync( db, site, 100, now ) )!;
	var left = await MemberBooking.RemoveMeAsync( db, Mail.Outbox, null, site, guest.BookingId, self, "Primary", now );
	Check( left.Problem?.Contains( "paying for a guest" ) == true && guest.PaidByMemberId == 100, "A member charged for a guest can't take themselves off online." );
	await db.Bookings.Where( b => b.Id == guest.BookingId ).ExecuteDeleteAsync();
	db.ChangeTracker.Clear();
	Console.WriteLine( "PASS: guests paid for by a member: cash, credit, charge, audit and payer removal." );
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
	async Task<string> Json( int id ) => await db.Database.SqlQuery<string>( $"SELECT Details AS Value FROM BookingAudit WHERE Id = {id}" ).SingleAsync();
	var mark = await db.BookingAudits.MaxAsync( a => (int?)a.Id ) ?? 0;

	Check( ( await BookingSave.SaveAsync( db, Mail.Outbox, site, reservation, "desk@example.test", now, true, account ) ).Saved is not null, "Audit check reservation saves." );
	var single = await Latest();
	db.ChangeTracker.Clear();
	var deleted = await BookingSave.DeleteAsync( db, site, single.Id, BookingRepeat.Scope.One, "desk@example.test", now, false, account, "  Rain  " );
	var trail = await AuditsAfter( mark );
	Check( trail.Count == 2 && trail[0] is { Action: BookingAuditAction.Created, Account: account, Courts: "950", ThroughDate: null } && trail[0].BookingId == single.Id
		&& trail[0].Details is CreatedDetails { Count: 1, Players: [ { Name: "Outdoor Only", Paid: "Cash" } ] } && trail[1].BookingId == single.Id,
		"A new booking writes a Created row with its id, and its delete keeps the id: " + ( trail.Count > 0 ? await Json( trail[0].Id ) : "none" ) );
	var audits = trail.Where( a => a.Action != BookingAuditAction.Created ).ToList();
	Check( deleted.Problem is null && !await db.Bookings.AnyAsync( b => b.Id == single.Id ) && !await db.BookingSegments.AnyAsync( s => s.BookingId == single.Id )
		&& !await db.BookingPlayers.AnyAsync( p => p.BookingId == single.Id ) && !await db.BookingSlots.AnyAsync( s => s.Court.Number == 950 ),
		"Deleting a booking removes it with its segments, slots and players." );
	Check( audits.Count == 1 && audits[0] is { Action: BookingAuditAction.Deleted, ByClosure: false, Account: account, Reason: "Rain", Courts: "950", Type: "Reservation", ThroughDate: null }
		&& audits[0].Date == new DateOnly( 2026, 12, 20 ) && audits[0].Details is DeletedBookingDetails { BallMachines: 0, BallMachinePaid: null, Players: [ { Name: "Outdoor Only", MemberOrGuest: "Guest", RateType: "Court Time", Paid: "Cash" } ] }
		&& await Json( audits[0].Id ) == """{"Kind":"DeletedBooking","Players":[{"Name":"Outdoor Only","MemberOrGuest":"Guest","RateType":"Court Time","Paid":"Cash"}],"BallMachines":0}""",
		"A single delete writes one Deleted row: " + ( audits.Count == 1 ? await Json( audits[0].Id ) : audits.Count.ToString() ) );

	db.ChangeTracker.Clear();
	mark = await db.BookingAudits.MaxAsync( a => (int?)a.Id ) ?? 0;
	await BookingSave.SaveAsync( db, Mail.Outbox, site, reservation, "desk@example.test", now, true, account );
	var waived = await Latest();
	db.ChangeTracker.Clear();
	mark = await db.BookingAudits.MaxAsync( a => (int?)a.Id ) ?? 0;
	var waive = await BookingSave.SaveAsync( db, Mail.Outbox, site, reservation with { BookingId = waived.Id, Players = [ new( 102, null, rate.Id, null, true, null ) ] }, "desk@example.test", now, true, account );
	audits = await AuditsAfter( mark );
	Check( waive.Saved is not null && audits.Count == 1 && audits[0] is { Action: BookingAuditAction.Changed, ReducesCharge: true } && audits[0].BookingId == waived.Id
		&& await Json( audits[0].Id ) == """{"Kind":"Changed","Changes":[{"Field":"Guest Fee","Player":"Outdoor Only","Before":"$15","After":"Waived"},{"Field":"Paid","Player":"Outdoor Only","Before":"Cash"}],"Reductions":[{"Kind":"FeeWaived","Player":"Outdoor Only","Before":"$15","After":"$0"}],"Count":1}"""
		&& await db.Database.SqlQuery<string>( $"SELECT json_extract( Details, '$.Reductions[0].Kind' ) AS Value FROM BookingAudit WHERE Id = {audits[0].Id}" ).SingleAsync() == "FeeWaived",
		"Waiving a guest fee writes a Changed row that lowers the charge: " + ( audits.Count == 1 ? await Json( audits[0].Id ) : audits.Count.ToString() ) );
	db.ChangeTracker.Clear();
	mark = await db.BookingAudits.MaxAsync( a => (int?)a.Id ) ?? 0;
	var raised = await BookingSave.SaveAsync( db, Mail.Outbox, site, reservation with { BookingId = waived.Id, Players = [ new( 102, null, rate.Id, null, true, "Credit" ), new( 100, null, rate.Id, null, false, null ) ] }, "desk@example.test", now, true, account );
	audits = await AuditsAfter( mark );
	Check( raised.Saved is not null && audits.Count == 1 && audits[0] is { Action: BookingAuditAction.Changed, ReducesCharge: false }
		&& audits[0].Details is ChangedDetails { Changes: [ { Field: "Paid", After: "Credit" }, { Field: "Player", Before: null } ] },
		"Adding a player or a payment writes a Changed row that lowers nothing: " + ( audits.Count == 1 ? await Json( audits[0].Id ) : audits.Count.ToString() ) );
	db.ChangeTracker.Clear();
	mark = await db.BookingAudits.MaxAsync( a => (int?)a.Id ) ?? 0;
	var unchanged = await BookingSave.SaveAsync( db, Mail.Outbox, site, reservation with { BookingId = waived.Id, Players = [ new( 102, null, rate.Id, null, true, "Credit" ), new( 100, null, rate.Id, null, false, null ) ] }, "desk@example.test", now, true, account );
	Check( unchanged.Saved is not null && ( await AuditsAfter( mark ) ).Count == 0, "A save that changes nothing writes no row." );

	db.ChangeTracker.Clear();
	var rescheduled = await BookingSave.SaveAsync( db, Mail.Outbox, site, reservation with { Date = "2026-12-21", Start = 660, End = 720, Segments = [ new( 660, [ 950 ] ) ], BookingId = waived.Id, Reschedule = true }, "desk@example.test", now, true, account );
	var moved = await db.Bookings.AsNoTracking().Include( b => b.Segments ).ThenInclude( s => s.Slots ).SingleOrDefaultAsync( b => b.Id == waived.Id );
	Check( rescheduled.Saved is not null && moved is { Date.Day: 21, Start.Hour: 11 } && moved.Segments.SelectMany( s => s.Slots ).All( s => s.Date == moved.Date )
		&& !await db.Bookings.AnyAsync( b => b.Date == new DateOnly( 2026, 12, 20 ) && b.Segments.Any( s => s.Court.Number == 950 ) ),
		"A new Date on Edit moves the booking in place, keeping its id: " + rescheduled.Problem?.Message );

	db.ChangeTracker.Clear();
	var rain = new Booking { SiteId = 1, Date = new( 2026, 12, 22 ), Start = new( 9, 0 ), End = new( 10, 0 ), Type = BookingType.Program, ProgramName = "Rain Class", CreatedBy = "verify", RainFromBookingId = waived.Id };
	db.Bookings.Add( rain );
	await SaveFixtureAsync( db );
	db.ChangeTracker.Clear();
	await BookingSave.DeleteAsync( db, site, waived.Id, BookingRepeat.Scope.One, "desk@example.test", now, false, account );
	Check( ( await db.Bookings.AsNoTracking().SingleAsync( b => b.Id == rain.Id ) ).RainFromBookingId is null, "Deleting a rained-out booking clears the rain link." );

	db.ChangeTracker.Clear();
	mark = await db.BookingAudits.MaxAsync( a => (int?)a.Id ) ?? 0;
	var weekly = new BookingSave.Input( "2026-12-06", 600, 660, "Pct", [ new( 600, [ 950 ] ) ], [], false, null, null, null, null, null, true, RepeatUntil: "2026-12-27" );
	Check( ( await BookingSave.SaveAsync( db, Mail.Outbox, site, weekly, "desk@example.test", now, true, account ) ).Saved is not null, "Audit check series saves." );
	var series = await db.Bookings.AsNoTracking().Where( b => b.SeriesId != null && b.Segments.Any( s => s.Court.Number == 950 ) ).OrderBy( b => b.Date ).ToListAsync();

	db.ChangeTracker.Clear();
	var one = await BookingSave.SaveAsync( db, Mail.Outbox, site, weekly with { Date = "2026-12-13", Start = 660, End = 720, Segments = [ new( 660, [ 950 ] ) ], Notes = "This one", BookingId = series[1].Id, Scope = "one", RepeatUntil = null }, "desk@example.test", now, true, account );
	var afterOne = await db.Bookings.AsNoTracking().Where( b => b.SeriesId == series[0].SeriesId ).OrderBy( b => b.Date ).ToListAsync();
	Check( one.Saved is not null && afterOne.Count == 4 && afterOne[1] is { Start.Hour: 11, Notes: "This one" } && afterOne.Where( b => b.Id != series[1].Id ).All( b => b.Start.Hour == 10 && b.Notes is null ),
		"Edit This One changes only that date, which stays in its series: " + one.Problem?.Message );
	db.ChangeTracker.Clear();
	var follow = await BookingSave.SaveAsync( db, Mail.Outbox, site, weekly with { Date = "2026-12-20", Start = 780, End = 840, Segments = [ new( 780, [ 950 ] ) ], Notes = "From here", BookingId = series[2].Id, Scope = "following", RepeatUntil = null }, "desk@example.test", now, true, account );
	var afterFollow = await db.Bookings.AsNoTracking().Where( b => b.SeriesId == series[0].SeriesId ).OrderBy( b => b.Date ).ToListAsync();
	Check( follow.Saved is { Following: 1 } && afterFollow.Select( b => b.Notes ).SequenceEqual( [ null, "This one", "From here", "From here" ] ) && afterFollow[2].Start.Hour == 10 && afterFollow[3].Start.Hour == 10,
		"Edit This and All That Follow changes only Desk Notes from that date on: " + follow.Problem?.Message );
	db.ChangeTracker.Clear();
	var dragged = await BookingMove.MoveAsync( db, Mail.Outbox, site, new BookingMove.Input( series[0].Id, 720, [ 950 ], true ), "desk@example.test", now, true, account );
	Check( dragged.Problem is not null && ( await db.Bookings.AsNoTracking().SingleAsync( b => b.Id == series[0].Id ) ).Start.Hour == 10, "A series booking can't be dragged." );

	db.ChangeTracker.Clear();
	var dated = weekly with { Start = 600, End = 660, Segments = [ new( 600, [ 950 ] ) ], Notes = "From here", Scope = "one", RepeatUntil = null };
	var seriesMoved = await BookingSave.SaveAsync( db, Mail.Outbox, site, dated with { Date = "2026-12-28", BookingId = series[3].Id, Reschedule = true }, "desk@example.test", now, true, account );
	var movedDate = await db.Bookings.AsNoTracking().Include( b => b.Series ).SingleAsync( b => b.Id == series[3].Id );
	Check( seriesMoved.Saved is not null && movedDate.Date == new DateOnly( 2026, 12, 28 ) && movedDate.SeriesId == series[0].SeriesId && movedDate.Series!.LastDate == new DateOnly( 2026, 12, 28 ),
		"Edit This One moves one date of a series to another day, keeping its id and series: " + seriesMoved.Problem?.Message );
	db.ChangeTracker.Clear();
	var taken = await BookingSave.SaveAsync( db, Mail.Outbox, site, dated with { Date = "2026-12-28", BookingId = series[2].Id, Reschedule = true }, "desk@example.test", now, true, account );
	var takenAfter = await db.Bookings.AsNoTracking().SingleAsync( b => b.Id == series[2].Id );
	Check( taken.Problem is { Field: BookingSave.ClashField } && takenAfter.Date == new DateOnly( 2026, 12, 20 ), "A move onto a court that's taken is refused and changes nothing: " + taken.Problem?.Message );
	db.ChangeTracker.Clear();
	var editMove = await BookingSave.SaveAsync( db, Mail.Outbox, site, dated with { Date = "2026-12-29", BookingId = series[2].Id }, "desk@example.test", now, true, account );
	db.ChangeTracker.Clear();
	Check( editMove.Problem is { } && editMove.Problem.Message.Contains( "only with Reschedule" ) && ( await db.Bookings.AsNoTracking().SingleAsync( b => b.Id == series[2].Id ) ).Date == new DateOnly( 2026, 12, 20 ), "An Edit save that changes the date is refused, even for Admin: " + editMove.Problem?.Message );
	var pastMove = await BookingSave.SaveAsync( db, Mail.Outbox, site, dated with { Date = "2020-01-06", BookingId = series[2].Id, Reschedule = true }, "desk@example.test", now, true, account );
	Check( pastMove.Problem is not null && ( await db.Bookings.AsNoTracking().SingleAsync( b => b.Id == series[2].Id ) ).Date == new DateOnly( 2026, 12, 20 ), "A date change onto a past day is refused, even for Admin." );
	db.ChangeTracker.Clear();
	await BookingSave.SaveAsync( db, Mail.Outbox, site, dated with { Date = "2026-12-27", BookingId = series[3].Id, Reschedule = true }, "desk@example.test", now, true, account );

	db.ChangeTracker.Clear();
	await BookingSave.DeleteAsync( db, site, series[1].Id, BookingRepeat.Scope.Following, "desk@example.test", now, false, account, "Season ends early" );
	trail = await AuditsAfter( mark );
	Check( trail.FirstOrDefault() is { Action: BookingAuditAction.Created, Details: CreatedDetails { Count: 4 } } seriesRow && seriesRow.BookingId == series[0].Id && seriesRow.SeriesId == series[0].SeriesId && seriesRow.ThroughDate == new DateOnly( 2026, 12, 27 ),
		"A new series writes one Created row with its first booking, series and last date." );
	Check( trail.Any( a => a is { Action: BookingAuditAction.Changed, Details: ChangedDetails { Count: 2, Changes: [ { Field: "Desk Notes", After: "From here" } ] } } && a.ThroughDate == new DateOnly( 2026, 12, 27 ) ),
		"Edit This and All That Follow writes one Changed row for the dates it changed." );
	Check( trail.Any( a => a is { Action: BookingAuditAction.Moved } && a.BookingId == series[3].Id && a.Details is ChangedDetails { Changes: [ { Field: "Date" } ] } ),
		"Reschedule writes a Moved row." );
	audits = trail.Where( a => a.Action == BookingAuditAction.Deleted ).ToList();
	var rule = await db.BookingSeries.AsNoTracking().SingleOrDefaultAsync( s => s.Id == series[0].SeriesId );
	Check( series.Count == 4 && audits.Count == 1 && audits[0] is { Reason: "Season ends early", Courts: "950", Type: "Permanent Court Time", GroupProgramInstructor: "No Group" }
		&& audits[0].Date == new DateOnly( 2026, 12, 13 ) && audits[0].ThroughDate == new DateOnly( 2026, 12, 27 )
		&& await Json( audits[0].Id ) == """{"Kind":"DeletedSeries","Count":3,"First":"2026-12-13","Last":"2026-12-27","Players":[],"BallMachines":0}"""
		&& await db.Bookings.CountAsync( b => b.SeriesId == series[0].SeriesId ) == 1 && rule?.LastDate == new DateOnly( 2026, 12, 12 ),
		"Deleting a series from a date writes one row and ends the series: " + ( audits.Count == 1 ? await Json( audits[0].Id ) : audits.Count.ToString() ) );
	db.ChangeTracker.Clear();
	await BookingSave.DeleteAsync( db, site, series[0].Id, BookingRepeat.Scope.One, "desk@example.test", now, false, account );
	Check( !await db.BookingSeries.AnyAsync( s => s.Id == series[0].SeriesId ), "A series goes with its last booking." );

	db.ChangeTracker.Clear();
	await BookingSave.SaveAsync( db, Mail.Outbox, site, reservation with { Date = "2026-12-23" }, "desk@example.test", now, true, account );
	var loose = await Latest();
	db.ChangeTracker.Clear();
	mark = await db.BookingAudits.MaxAsync( a => (int?)a.Id ) ?? 0;
	var drop = await BookingMove.MoveAsync( db, Mail.Outbox, site, new BookingMove.Input( loose.Id, 720, [ 950 ], true ), "desk@example.test", now, true, account );
	Check( drop.Moved is not null && ( await db.Bookings.AsNoTracking().SingleAsync( b => b.Id == loose.Id ) ).Start.Hour == 12, "A single booking still drags: " + drop.Problem?.Message );
	audits = await AuditsAfter( mark );
	Check( audits.Count == 1 && audits[0] is { Action: BookingAuditAction.Moved, ReducesCharge: false } && audits[0].Details is ChangedDetails { Changes: [ { Field: "Time", Before: "10am-11am", After: "12pm-1pm" } ] },
		"A drag writes a Moved row: " + ( audits.Count == 1 ? await Json( audits[0].Id ) : audits.Count.ToString() ) );

	db.ChangeTracker.Clear();
	await BookingSave.SaveAsync( db, Mail.Outbox, site, reservation, "desk@example.test", now, true, account );
	var closedOver = await Latest();
	db.ChangeTracker.Clear();
	mark = await db.BookingAudits.MaxAsync( a => (int?)a.Id ) ?? 0;
	var closing = await BookingSave.SaveAsync( db, Mail.Outbox, site, reservation with { Type = "Closed", Players = [], Reason = "Net repair" }, "desk@example.test", now, true, account );
	audits = ( await AuditsAfter( mark ) ).Where( a => a.Action != BookingAuditAction.Created ).ToList();
	Check( closing.Saved is not null && !await db.Bookings.AnyAsync( b => b.Id == closedOver.Id ) && audits.Count == 1
		&& audits[0] is { Action: BookingAuditAction.Deleted, ByClosure: true, Reason: "Net repair", Type: "Reservation" },
		"A Closed booking deletes what it covers with one closure row: " + closing.Problem?.Message );

	db.ChangeTracker.Clear();
	var pastNow = new DateTime( 2026, 12, 25, 12, 0, 0 );
	var farNow = new DateTime( 2026, 12, 29, 12, 0, 0 );
	var overSaved = await BookingSave.SaveAsync( db, Mail.Outbox, site, reservation with { Date = "2026-12-24" }, "desk@example.test", now, true, account );
	Check( overSaved.Saved is not null, "A booking to end saves: " + overSaved.Problem?.Message );
	var over = await Latest();
	var overInput = reservation with { Date = "2026-12-24", BookingId = over.Id };
	db.ChangeTracker.Clear();

	var retyped = await BookingSave.SaveAsync( db, Mail.Outbox, site, overInput with { Type = "PrivateLesson" }, "desk@example.test", pastNow, false, account );
	db.ChangeTracker.Clear();
	Check( retyped.Problem is { } && retyped.Problem.Message.Contains( "keeps its type" ) && ( await db.Bookings.AsNoTracking().SingleAsync( b => b.Id == over.Id ) ).Type == BookingType.Reservation,
		"A booking that's already over keeps its type: " + retyped.Problem?.Message );

	var lockGroups = new[] { new PctGroup { SiteId = site.Id, Name = "Locked A" }, new PctGroup { SiteId = site.Id, Name = "Locked B" } };
	db.PctGroups.AddRange( lockGroups );
	await db.SaveChangesAsync();
	db.ChangeTracker.Clear();

	var lockPct = reservation with { Date = "2026-12-22", Start = 600, End = 660, Segments = [ new( 600, [ 950 ] ) ], Players = [], Type = "Pct", GroupId = lockGroups[ 0 ].Id };
	var lockProgram = reservation with { Date = "2026-12-22", Start = 660, End = 720, Segments = [ new( 660, [ 950 ] ) ], Players = [], Type = "Program", ProgramName = "Clinic A" };
	var lockLesson = reservation with { Date = "2026-12-22", Start = 720, End = 780, Segments = [ new( 720, [ 950 ] ) ], Type = "PrivateLesson", Instructor = "Coach A" };
	var lockRefusals = new List<(BookingSave.Input Saved, BookingSave.Input Changed, string Says)>
	{
		( lockPct, lockPct with { GroupId = lockGroups[ 1 ].Id }, "keeps its group" ),
		( lockProgram, lockProgram with { ProgramName = "Clinic B" }, "keeps its program" ),
		( lockLesson, lockLesson with { Instructor = "Coach B" }, "keeps its instructor" )
	};

	foreach ( var (saved, changed, says) in lockRefusals )
	{
		db.ChangeTracker.Clear();
		var made = await BookingSave.SaveAsync( db, Mail.Outbox, site, saved, "desk@example.test", now, true, account );
		var row = await Latest();
		db.ChangeTracker.Clear();
		var refused = await BookingSave.SaveAsync( db, Mail.Outbox, site, changed with { BookingId = row.Id }, "desk@example.test", pastNow, false, account );
		db.ChangeTracker.Clear();
		var kept = await db.Bookings.AsNoTracking().SingleAsync( b => b.Id == row.Id );
		Check( made.Saved is not null && refused.Problem is { } && refused.Problem.Message.Contains( says ) && kept.PctGroupId == saved.GroupId &&kept.Instructor == saved.Instructor && kept.ProgramName == saved.ProgramName,
			$"A booking that's already over {says}: " + ( refused.Problem?.Message ?? made.Problem?.Message ) );

		var same = await BookingSave.SaveAsync( db, Mail.Outbox, site, saved with { BookingId = row.Id, Notes = "Same pick" }, "desk@example.test", pastNow, false, account );
		db.ChangeTracker.Clear();
		Check( same.Saved is not null, $"An ended booking can still be saved with the same {says.Replace( "keeps its ", "" )}: " + same.Problem?.Message );
	}

	mark = await db.BookingAudits.MaxAsync( a => (int?)a.Id ) ?? 0;
	var billing = await BookingSave.SaveAsync( db, Mail.Outbox, site, overInput with { Players = [ new( 102, null, rate.Id, null, true, null ), new( 100, null, rate.Id, null, false, "Cash" ) ], BallMachine = true, Notes = "Billing fix" }, "desk@example.test", pastNow, false, account );
	db.ChangeTracker.Clear();
	var billed = await db.Bookings.AsNoTracking().Include( b => b.Players ).Include( b => b.Segments ).ThenInclude( s => s.Slots ).SingleAsync( b => b.Id == over.Id );
	audits = await AuditsAfter( mark );
	Check( billing.Saved is not null && billed is { BallMachine: true, Notes: "Billing fix", Start.Hour: 10 } && billed.Players.Count == 2 && billed.Segments.Count == 1 && billed.Segments.Sum( s => s.Slots.Count ) == 2
		&& audits.Count == 1 && audits[0] is { Action: BookingAuditAction.Changed, ReducesCharge: true },
		"Staff take players, ball machine and desk notes on a booking one day past, with the charge-reduction row: " + billing.Problem?.Message );

	var reTimed = await BookingSave.SaveAsync( db, Mail.Outbox, site, overInput with { Start = 720, End = 780, Segments = [ new( 720, [ 950 ] ) ], Players = [ new( 100, null, rate.Id, null, false, "Cash" ) ] }, "desk@example.test", pastNow, false, account );
	db.ChangeTracker.Clear();
	var retimed = await db.Bookings.AsNoTracking().Include( b => b.Segments ).ThenInclude( s => s.Slots ).SingleAsync( b => b.Id == over.Id );
	Check( reTimed.Saved is not null && retimed.Start.Hour == 12 && retimed.Segments.Count == 1 && retimed.Segments.Sum( s => s.Slots.Count ) == 2, "Staff change the time of a booking one day past: " + reTimed.Problem?.Message );

	var early = await BookingSave.SaveAsync( db, Mail.Outbox, site, reservation with { Date = "2026-12-25", Start = 480, End = 540, Segments = [ new( 480, [ 950 ] ) ] }, "desk@example.test", pastNow, false, account );
	Check( early.Saved is not null, "Staff book a start already past today: " + early.Problem?.Message );
	db.ChangeTracker.Clear();

	var edge = new DateTime( 2026, 12, 28, 12, 0, 0 );
	var atEdge = await BookingSave.SaveAsync( db, Mail.Outbox, site, overInput with { Start = 900, End = 960, Segments = [ new( 900, [ 950 ] ) ], Notes = "Edge" }, "desk@example.test", edge, false, account );
	db.ChangeTracker.Clear();
	Check( atEdge.Saved is not null, "Staff change a booking on the fourth day back: " + atEdge.Problem?.Message );

	var staffEdit = await BookingSave.SaveAsync( db, Mail.Outbox, site, overInput with { Start = 900, End = 960, Segments = [ new( 900, [ 950 ] ) ], Notes = "Staff" }, "desk@example.test", farNow, false, account );
	var staffNew = await BookingSave.SaveAsync( db, Mail.Outbox, site, reservation with { Date = "2026-12-22", Start = 720, End = 780, Segments = [ new( 720, [ 950 ] ) ] }, "desk@example.test", farNow, false, account );
	db.ChangeTracker.Clear();
	var staffDelete = await BookingSave.DeleteAsync( db, site, over.Id, BookingRepeat.Scope.One, "desk@example.test", farNow, false, account );
	Check( new[] { staffEdit.Problem?.Message, staffNew.Problem?.Message, staffDelete.Problem }.All( m => m is not null && m.Contains( "Only an Admin" ) ) && await db.Bookings.AnyAsync( b => b.Id == over.Id ),
		"Staff can't change, book or delete five days back; the booking stays." );
	var endedMove = await BookingSave.SaveAsync( db, Mail.Outbox, site, overInput with { Date = "2026-12-30", Start = 900, End = 960, Segments = [ new( 900, [ 950 ] ) ], Reschedule = true }, "admin@example.test", pastNow, true, account );
	db.ChangeTracker.Clear();
	Check( endedMove.Problem is not null && ( await db.Bookings.AsNoTracking().SingleAsync( b => b.Id == over.Id ) ).Date == new DateOnly( 2026, 12, 24 ), "A date change on an ended booking is refused, even for Admin." );
	var adminEdit = await BookingSave.SaveAsync( db, Mail.Outbox, site, overInput with { Start = 900, End = 960, Segments = [ new( 900, [ 950 ] ) ], Notes = "Admin" }, "admin@example.test", farNow, true, account );
	Check( adminEdit.Saved is not null, "Admin changes a booking any number of days back: " + adminEdit.Problem?.Message );

	var staffDeleted = await BookingSave.DeleteAsync( db, site, over.Id, BookingRepeat.Scope.One, "desk@example.test", edge, false, account );
	Check( staffDeleted.Problem is null && !await db.Bookings.AnyAsync( b => b.Id == over.Id ), "Staff delete a booking on the fourth day back: " + staffDeleted.Problem );

	db.ChangeTracker.Clear();
	await db.Bookings.Where( b => b.Id == rain.Id || b.Segments.Any( s => s.Court.Number == 950 ) ).ExecuteDeleteAsync();
	await db.Courts.Where( c => c.Number == 950 ).ExecuteDeleteAsync();
	await db.BookingAudits.Where( a => a.Id > start ).ExecuteDeleteAsync();
	Console.WriteLine( "PASS: booking deletes, audit rows, Reschedule in place, series scopes and drag." );
}

static async Task SaveFixtureAsync( RtcDbContext db )
{
	db.AuditExempt = true;
	try { await db.SaveChangesAsync(); }
	finally { db.AuditExempt = false; }
}

static async Task DropInChecksAsync( RtcDbContext db )
{
	db.ChangeTracker.Clear();
	var now = new DateTime( 2026, 12, 8, 18, 30, 0 );
	var site = await db.Sites.SingleAsync( s => s.Id == 1 );
	var program = new SiteProgram { SiteId = site.Id, Name = "Tuesday Drill", Slug = "tuesday-drill", RecordDropInNames = true, PriceCents = 1800, PublicPriceCents = 2800, PriceUnit = "Visit" };
	var member = new Member { FirstName = "Tuesday", LastName = "Member" };
	var guest = new Member { FirstName = "Tuesday", LastName = "Visitor" };
	db.Members.AddRange( member, guest );
	db.Memberships.Add( new Membership { SiteId = site.Id, Member = member, MembershipDueId = 1 } );
	db.SitePrograms.Add( program );
	await db.SaveChangesAsync();
	var input = new BookingSave.Input( "2026-12-08", 1050, 1140, "Program", [ new( 1050, [ 1 ] ) ], [], false, null, null, null, null, null, true, ProgramId: program.Id, RepeatUntil: "2026-12-22" );
	var created = await BookingSave.SaveAsync( db, Mail.Outbox, site, input, "admin", now, true );
	Check( created.Saved != null, "Reserve a recurring drop-in without players: " + created.Problem?.Message );
	var classes = await db.Bookings.Where( b => b.SiteProgramId == program.Id ).OrderBy( b => b.Date ).ToListAsync();
	BookingSave.PlayerInput Person( int id, string? paid = null ) => new( id, null, 0, null, false, paid );
	var edit = input with { BookingId = classes[0].Id, Scope = "one", RepeatUntil = null };
	var saved = await BookingSave.RecordNamesAsync( db, site, new( classes[0].Id, [ Person( member.Id ), Person( guest.Id ) ], true ), "desk", "Desk (desk@example.test)", now, false );
	Check( saved.Saved != null, "Staff record who showed up on the class day: " + saved.Problem?.Message );
	var rollCall = await db.BookingAudits.AsNoTracking().Where( a => a.BookingId == classes[0].Id && a.Action == BookingAuditAction.DropInAdded ).ToListAsync();
	Check( rollCall.Count == 2 && rollCall.All( a => a.Details is DropInDetails { Online: false } && !a.ReducesCharge ), "Recording names writes a DropInAdded row per name." );
	db.ChangeTracker.Clear();
	var actual = await db.BookingPlayers.Where( p => p.Booking.SiteProgramId == program.Id ).OrderByDescending( p => p.IsMember ).ToListAsync();
	Check( actual.Count == 2 && actual.All( p => p.BookingId == classes[0].Id && p.GuestFeeCents == 0 && !p.GuestFeeWaived && p.CourtRateId == null ) && actual[0].RateCents == 1800 && actual[1].RateCents == 2800, "Only the attended occurrence gets flat member/public charges, without guest fees." );
	Check( ( await PublicBookingView.ListAsync( db, site.Id, classes[0].Date ) ).Single( b => b.BookingId == classes[0].Id ).Display?.Contains( "Tuesday Member" ) != true, "Class attendance is never public." );
	Check( await BookingVisits.Query( db, now ).CountAsync( p => p.BookingId == classes[0].Id && !p.IsMember ) == 1, "The drop-in guest counts as a visit." );
	var unpaid = await PaymentNeeded.ListAsync( db, site.Id, classes[0].Date );
	Check( unpaid.Single( p => p.BookingId == classes[0].Id ).Payers.Count == 0
		&& !await PaymentNeeded.SetAsync( db, site.Code, actual[1].Id, PaymentMethod.Charge, "desk", "Desk (desk@example.test)", now, member.Id )
		&& ( await BookingSave.RecordNamesAsync( db, site, new( classes[0].Id, [ Person( member.Id ), Person( guest.Id, "Charge" ) with { PaidByMemberId = member.Id } ], true ), "desk", "Desk (desk@example.test)", now, false ) ).Saved is not null
		&& await db.BookingPlayers.AsNoTracking().AnyAsync( p => p.Id == actual[1].Id && p.PaidBy == null && p.PaidByMemberId == null ), "A member can't pay for a drop-in guest." );
	Check( unpaid.Single( p => p.BookingId == classes[0].Id ).Id == actual[1].Id && await PaymentNeeded.SetAsync( db, site.Code, actual[1].Id, PaymentMethod.Credit, "desk", "Desk (desk@example.test)", now ), "Payment Needed lists and collects only the drop-in guest's payment." );

	var desk = await UpcomingDropIns.StaffAsync( db, site, now, null );
	Check( desk.Title == UpcomingDropIns.TodayTitle && desk.Items.All( i => i.Names && i.Attend is null ), "Staff who aren't members see only today's classes, to record." );
	var self = ( await MemberBookings.StatusAsync( db, site, member.Id, now ) )!;
	var both = await UpcomingDropIns.StaffAsync( db, site, now, self );
	Check( both.Title == UpcomingDropIns.UpcomingTitle && both.Items.Single( i => i.BookingId == classes[0].Id ) is { Names: true, Attend: null }
		&& both.Items.Single( i => i.BookingId == classes[1].Id ) is { Names: false, Attend: MemberBookings.AttendJoin }, "Staff who are members see today's classes to record and upcoming ones to join." );
	Check( ( await UpcomingDropIns.StaffAsync( db, site, now.AddDays( 1 ), self ) ).Items.Any( i => i.BookingId == classes[1].Id ), "Upcoming classes show on a day without any." );

	var items = await StaffBookings.ListAsync( db, site.Id, classes[0].Date );
	Check( items.Where( i => i.BookingId == classes[0].Id ).All( i => i.DropIn ), "A drop-in class's chips carry the Record Who Showed Up flag." );

	var main = await BookingSave.SaveAsync( db, Mail.Outbox, site, edit with { Players = [], Notes = "Main dialog" }, "admin", now, true );
	db.ChangeTracker.Clear();
	Check( main.Saved != null && await db.BookingPlayers.CountAsync( p => p.BookingId == classes[0].Id ) == 2, "Editing the class in the main dialog leaves who showed up alone: " + main.Problem?.Message );
	var pickerOnSeries = await BookingSave.SaveAsync( db, Mail.Outbox, site, edit with { Players = [ Person( member.Id ) ], Scope = "following" }, "admin", now, true );
	db.ChangeTracker.Clear();
	Check( await db.BookingPlayers.CountAsync( p => p.Booking.SiteProgramId == program.Id && p.BookingId != classes[0].Id ) == 0 && pickerOnSeries.Problem is null, "Edit This and All That Follow never copies names to later dates." );

	var later = now.AddDays( 1 );
	var edge = now.AddDays( BookingDialog.StaffPastDays );
	var tooLate = now.AddDays( BookingDialog.StaffPastDays + 1 );
	await db.SitePrograms.Where( p => p.Id == program.Id ).ExecuteUpdateAsync( s => s.SetProperty( p => p.PublicPriceCents, (int?)null ) );
	db.ChangeTracker.Clear();
	var names = await BookingDialog.LoadBookingAsync( db, site, classes[0].Id, later, false, true );
	Check( names?.NamesOnly == true && names.ReadOnly is null && names.Booking?.Players.Count == 2, "Staff open Record Who Showed Up the day after the class." );
	var edgeView = await BookingDialog.LoadBookingAsync( db, site, classes[0].Id, edge, false, true );
	Check( edgeView?.NamesOnly == true && edgeView.ReadOnly is null, "Staff open Record Who Showed Up on the fourth day after the class." );
	var add = await BookingSave.RecordNamesAsync( db, site, new( classes[0].Id, [ Person( member.Id ), Person( guest.Id, "Credit" ), new( null, "Dropin Visitor", 0, null, false, "Cash" ) ], true ), "desk", "Desk (desk@example.test)", later, false );
	Check( add.Saved != null && await db.BookingPlayers.CountAsync( p => p.BookingId == classes[0].Id ) == 3 && await db.BookingPlayers.AnyAsync( p => p.BookingId == classes[0].Id && p.MemberId == guest.Id && p.RateCents == 2800 && p.PaidBy == PaymentMethod.Credit ) && await db.BookingPlayers.AnyAsync( p => p.Name == "Dropin Visitor" && p.RateCents == 1800 && p.PaidBy == PaymentMethod.Cash ), "Names keep existing prices, and use the common price when public price is blank." );
	var refused = await BookingSave.RecordNamesAsync( db, site, new( classes[0].Id, [ Person( member.Id ) ], true ), "desk", "Desk (desk@example.test)", tooLate, false );
	Check( refused.Problem != null && await db.BookingPlayers.CountAsync( p => p.BookingId == classes[0].Id ) == 3, "Staff are refused five days after the class." );
	var early = await BookingSave.RecordNamesAsync( db, site, new( classes[1].Id, [ Person( member.Id ) ], true ), "desk", "Desk (desk@example.test)", now, false );
	Check( early.Problem != null && !await db.BookingPlayers.AnyAsync( p => p.BookingId == classes[1].Id ), "Staff are refused before the class day." );
	var lateView = await BookingDialog.LoadBookingAsync( db, site, classes[0].Id, tooLate, false, true );
	Check( lateView?.ReadOnly is not null && lateView.NamesOnly == false, "Staff see the class read-only five days after." );
	var pastEdit = await BookingSave.SaveAsync( db, Mail.Outbox, site, edit with { Notes = "Denied" }, "desk", tooLate, false );
	Check( pastEdit.Problem != null, "Past desk staff cannot change booking fields." );
	var removed = await BookingSave.RecordNamesAsync( db, site, new( classes[0].Id, [], true ), "admin", "Desk (desk@example.test)", tooLate, true );
	Check( removed.Saved != null && !await db.BookingPlayers.AnyAsync( p => p.BookingId == classes[0].Id ), "Admin records or clears names on any day." );
	Check( await db.BookingAudits.CountAsync( a => a.BookingId == classes[0].Id && a.Action == BookingAuditAction.DropInRemoved && a.ReducesCharge ) == 3
		&& await db.BookingAudits.AnyAsync( a => a.BookingId == classes[0].Id && a.Action == BookingAuditAction.Changed ),
		"Clearing names writes a DropInRemoved row per name, and a payment a Changed row." );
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

	var groups = ( await BookingDialog.LoadAsync( db, site, new DateOnly( 2026, 12, 8 ), new DateTime( 2026, 12, 8, 12, 0, 0 ) ) ).Programs;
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
			Check( !html.Contains( "/indoor/programs/hidden-drop-in" ) && !html.Contains( "/indoor/programs/quiet-clinic" ), $"{path} omits the programs set to Do Not List Publicly." );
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
	Check( form.Contains( "Record Drop In Names" ) && form.Contains( "Do Not List Publicly" ) && !form.Contains( "Track attendance" ) && !Switched( form ), "The Program editor offers Record Drop In Names and Do Not List Publicly, off for a listed class." );
	var hide = await SaveAsync( true );
	Check( hide.StatusCode == HttpStatusCode.Redirect && await SavedHiddenAsync(), $"Saving the Program editor with Do Not List Publicly on: {hide.StatusCode}." );
	await ListingAsync( false, "Hidden in the editor" );
	Check( Switched( await BodyAsync( admin, editor ) ), "The Program editor shows Do Not List Publicly on after it is saved." );
	var show = await SaveAsync( false );
	Check( show.StatusCode == HttpStatusCode.Redirect && !await SavedHiddenAsync(), $"Saving the Program editor with Do Not List Publicly off: {show.StatusCode}." );
	await ListingAsync( true, "Listed again in the editor" );
	Console.WriteLine( "PASS: Drop In Programs picker group, and Do Not List Publicly in the editor, menu, site and program pages, 404 guesses, with direct URLs still open." );
}

static async Task TypedGuestChecksAsync( RtcDbContext db )
{
	var site = await db.Sites.SingleAsync( s => s.Id == 1 );
	var rate = await db.CourtRates.SingleAsync( r => r.SiteId == 1 );
	var now = new DateTime( 2026, 12, 1, 12, 0, 0 );
	var input = new BookingSave.Input( "2026-12-01", 900, 960, null, [ new( 900, [ 1 ] ) ], [ new( null, "Typed Guest", rate.Id, null, false, null ) ], false, null, null, null, null, null, false );
	var confirmation = await BookingSave.SaveAsync( db, Mail.Outbox, site, input, "verify@example.test", now, true );
	Check( confirmation.Saved is null && !await db.Members.AnyAsync( m => m.FirstName == "Typed" ), "Declining a typed-guest confirmation creates neither a person nor memberships." );
	var failed = await BookingSave.SaveAsync( db, Mail.Outbox, site, input with { Confirmed = true, Start = 780, End = 840, Segments = [ new( 780, [ 1 ] ) ] }, "verify@example.test", now, true );
	Check( failed.Problem is not null && !await db.Members.AnyAsync( m => m.FirstName == "Typed" ), "A conflicting booking cannot leave a typed guest behind." );
	var saved = await BookingSave.SaveAsync( db, Mail.Outbox, site, input with { Confirmed = true }, "verify@example.test", now, true );
	Check( saved.Saved is not null, "Typed guest booking saves: " + saved.Problem?.Message );
	var guest = await db.Members.Include( m => m.Memberships ).SingleAsync( m => m.FirstName == "Typed" );
	Check( guest.Memberships.Count == 0, "A typed guest is saved without site memberships." );
	Check( guest.CreatedAt == now, "A guest created by a booking save gets a created date." );
	var reused = await BookingSave.SaveAsync( db, Mail.Outbox, site, input with { Confirmed = true, Start = 840, End = 900, Segments = [ new( 840, [ 1 ] ) ] }, "verify@example.test", now, true );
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
	await DropInApplyWarningChecksAsync( services );
}

static async Task DropInApplyWarningChecksAsync( IServiceProvider services )
{
	var drafts = services.GetRequiredService<BrochureDrafts>();
	var today = ClubTime.Today( services.GetRequiredService<TimeProvider>() );
	using var scope = services.CreateScope();
	var live = scope.ServiceProvider.GetRequiredService<RtcDbContext>();
	live.AuditExempt = true;
	SiteProgram DropIn( string name ) => new() { SiteId = 1, Name = name, Slug = name.ToLowerInvariant().Replace( ' ', '-' ), RecordDropInNames = true, PriceCents = 1200, PriceUnit = "Visit", MaxDropIns = 8 };
	Booking Class( SiteProgram program, DateOnly date ) => new() { SiteId = 1, Date = date, Start = new( 9, 0 ), End = new( 10, 0 ), Type = BookingType.Program, SiteProgram = program, ProgramName = program.Name, CreatedBy = "verify" };
	var booked = DropIn( "Warning Drop In" );
	var pastOnly = DropIn( "Past Drop In" );
	live.Bookings.AddRange( Class( booked, today.AddDays( 3 ) ), Class( booked, today.AddDays( 10 ) ), Class( booked, today.AddDays( -7 ) ), Class( pastOnly, today.AddDays( -7 ) ) );
	await live.SaveChangesAsync();

	await drafts.CreateAsync( "indoor" );
	try
	{
		await using var draft = drafts.OpenDraft( "indoor" );
		Check( ( await Rtc.Web.Pages.Admin.Maintenance.DropInChanges.FindAsync( live, draft, "indoor", today ) ).Count == 0, "Apply warns about no drop-in program while the draft changes none." );
		foreach ( var program in await draft.SitePrograms.Where( p => p.Id == booked.Id || p.Id == pastOnly.Id ).ToListAsync() )
		{
			program.PriceCents = 1500;
			program.MaxDropIns = null;
		}
		await draft.SaveChangesAsync();
		var warnings = await Rtc.Web.Pages.Admin.Maintenance.DropInChanges.FindAsync( live, draft, "indoor", today );
		Check( warnings is [ { Name: "Warning Drop In", Classes: 2, Changes: [ "Price per Visit $12 to $15", "Max Drop Ins 8 to no limit" ] } ],
			"Apply warns about a drop-in program whose price and limit change while classes from today on are booked, and not one with only past classes: "
			+ string.Join( " | ", warnings.Select( w => $"{w.Name} {w.Classes} {string.Join( "; ", w.Changes )}" ) ) );
		( await draft.SitePrograms.SingleAsync( p => p.Id == booked.Id ) ).RecordDropInNames = false;
		await draft.SaveChangesAsync();
		Check( await Rtc.Web.Pages.Admin.Maintenance.DropInChanges.FindAsync( live, draft, "indoor", today ) is [ { Changes: [ "stops recording drop-in names, so its classes no longer show as drop-ins" ] } ],
			"Apply warns when a drop-in program with booked classes stops recording drop-in names." );
	}
	finally
	{
		drafts.Discard( "indoor" );
		live.Bookings.RemoveRange( await live.Bookings.Where( b => b.SiteProgramId == booked.Id || b.SiteProgramId == pastOnly.Id ).ToListAsync() );
		live.SitePrograms.RemoveRange( booked, pastOnly );
		await live.SaveChangesAsync();
	}
	Console.WriteLine( "PASS: Apply warns about drop-in programs changing under booked classes." );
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
		Check( Regex.Matches( list, "class=\"admin-row-link\"" ).Count == 25, "Each Members row has one link that opens the person on row click." );
	}
	var prefixedPage = await client.GetStringAsync( "/rtc/pros" );
	var display = prefixedPage.IndexOf( ">Indoor Court Display</a>", StringComparison.Ordinal );
	var dashboard = prefixedPage.IndexOf( ">Staff Dashboard</a>", StringComparison.Ordinal );
	var directory = prefixedPage.IndexOf( ">Member Directory</a>", StringComparison.Ordinal );
	var edit = prefixedPage.IndexOf( ">Edit Pros</a>", StringComparison.Ordinal );
	var rain = prefixedPage.IndexOf( ">Start Outdoor Rain Plan</button>", StringComparison.Ordinal );
	var close = prefixedPage.IndexOf( ">Close Indoor Now</button>", StringComparison.Ordinal );
	Check( dashboard >= 0 && dashboard < directory && directory < display && display < edit && edit < rain && rain < close
		&& prefixedPage.Contains( "href=\"/rtc/courts/indoor/display\"" ) && prefixedPage.Contains( "href=\"#rtc-i-pencil\"" )
		&& prefixedPage.Contains( "action=\"/rtc/courts/outdoor?handler=RainPlan\"" ) && prefixedPage.Contains( "data-close-dialog=\"indoor\"" )
		&& !prefixedPage.Contains( "Outdoor Court Display</a>" ) && !prefixedPage.Contains( ">Presentation</div>" ),
		"The public staff menu shows the in-season court actions, outdoor rain demo and pencil edit link in order, including off Court Availability." );
	using ( var scope = services.CreateScope() )
	{
		var db = scope.ServiceProvider.GetRequiredService<RtcDbContext>();
		var today = new DateOnly( 2026, 12, 1 );
		var season = new SiteSeason { SiteId = 2, Name = "Outdoor Test", FirstDate = today, LastDate = today };
		var hours = new SeasonHours { Season = season, Weekday = today.DayOfWeek, Opens = new( 8, 0 ), Closes = new( 20, 0 ) };
		var closure = new SiteException { SiteId = 2, Kind = SiteExceptionKind.Closed, FirstDate = today, LastDate = today,
			Opens = new( 12, 0 ), Closes = new( 20, 0 ), IsCloseNow = true };
		db.AddRange( season, hours, closure );
		await SaveFixtureAsync( db );

		var both = await client.GetStringAsync( "/rtc/pros" );
		Check( both.Contains( "href=\"/rtc/courts/outdoor/display\"" ) && both.Contains( "data-close-now=\"indoor\"" )
			&& both.Contains( "data-reopen=\"outdoor\"" ) && both.Contains( "data-close-plan=\"/rtc/courts/indoor?handler=CloseNow\"" )
			&& both.Contains( "data-close-reopen=\"/rtc/courts/outdoor?handler=Reopen\"" ),
			"Overlapping seasons show two court displays and route each closure action to its own site." );

		db.RemoveRange( closure, hours, season );
		await SaveFixtureAsync( db );
	}
	var guestsOn = await client.GetStringAsync( members + "?view=guests" );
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
		&& page1.Contains( "/members/merge/" ) && page2.Contains( "/members/merge/" ),
		"Guest Audit rows open their person on click and offer Merge for guests." );
	const string reportsUrl = "/admin/club/reports";
	var mainDashboard = await client.GetStringAsync( "/admin" );
	var clubDashboard = await client.GetStringAsync( "/admin/club" );
	var reportsIndex = await client.GetStringAsync( reportsUrl );
	var reportsCrumbs = Regex.Match( reportsIndex, @"<nav [^>]*admin-crumbs[^>]*>[\s\S]*?</nav>" ).Value;
	Check( mainDashboard.Contains( $"""<a href="{reportsUrl}" class="admin-row-link">Reports</a>""" )
		&& !clubDashboard.Contains( reportsUrl ) && reportsCrumbs.Contains( ">Dashboard</a>" ) && !reportsCrumbs.Contains( "/admin/club" ),
		"Reports has a standalone dashboard row and breadcrumb outside the club area." );
	Check( Regex.IsMatch( reportsIndex, "<a [^>]*target=\"_blank\"[^>]*>Program Court Assignments</a>" ),
		"Program Court Assignments opens in a new tab from Reports." );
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
		Check( !( await client.GetAsync( "/admin/club/reports/program-courts" ) ).IsSuccessStatusCode, role + " cannot open Program Court Assignments." );
		var rolePage = await client.GetStringAsync( "/courts/indoor" );
		Check( rolePage.Contains( ">Start Outdoor Rain Plan</button>" ) == ( role == "Bookings" ), role + " outdoor rain plan permissions." );
		if ( role == "Bookings" )
		{
			Check( ( await client.GetStringAsync( members + "/member/100" ) ).Contains( "data-membership-primary" )
				&& ( await client.GetStringAsync( members + "?view=guests" ) ).Contains( "/members/merge/" ),
				"Bookings staff can edit full memberships and open Merge." );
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
		var person = await db.Members.Include( m => m.Memberships ).SingleAsync( m => m.FirstName == "New" && m.LastName == "Person" );
		Check( person.CreatedAt != default && person.Memberships.All( m => m.CreatedAt != default && m.UpdatedAt == m.CreatedAt ), "A new member and each of their memberships get a created date." );
		var site1 = person.Memberships.Single( m => m.SiteId == 1 );
		var oldUpdate = new DateTime( 2020, 1, 1 );
		site1.UpdatedAt = oldUpdate;
		await db.SaveChangesAsync();
		var unchanged = Fields( "New", "Person", 1 );
		unchanged[ "Input.Memberships[0].NoCharge" ] = "true";
		unchanged[ "Input.Memberships[1].DueId" ] = "3";
		Check( ( await PostAsync( $"{members}/member/{person.Id}", unchanged ) ).StatusCode == HttpStatusCode.Redirect, "Saving a member without changes redirects." );
		db.ChangeTracker.Clear();
		Check( ( await db.Memberships.SingleAsync( m => m.Id == site1.Id ) ).UpdatedAt == oldUpdate, "A save that changes nothing leaves a membership's updated date alone." );
		unchanged[ "Input.Memberships[0].NoCharge" ] = "false";
		Check( ( await PostAsync( $"{members}/member/{person.Id}", unchanged ) ).StatusCode == HttpStatusCode.Redirect, "Changing a membership saves." );
		db.ChangeTracker.Clear();
		var changed = await db.Memberships.SingleAsync( m => m.Id == site1.Id );
		Check( changed.UpdatedAt > oldUpdate && changed.CreatedAt == site1.CreatedAt, "A changed membership moves its updated date but keeps its created date." );

		var listed = await client.GetStringAsync( members + "?q=New%20Person" );
		Check( listed.Contains( "Sort by Created" ) && listed.Contains( $"data-label=\"Created\">{Rtc.Web.Pages.Admin.Members.IndexModel.CreatedLabel( person.CreatedAt )}<" ), "The Members list shows a Created column." );

		var duplicate = Fields( "new", "PERSON", 1 );
		duplicate[ "Input.Memberships[0].DueId" ] = "";
		var asked = await PostAsync( members + "/member", duplicate );
		var askedHtml = WebUtility.HtmlDecode( await asked.Content.ReadAsStringAsync() );
		Check( asked.StatusCode == HttpStatusCode.OK && askedHtml.Contains( "A person named 'New Person' already exists (no email). Create another?" ) && await db.Members.CountAsync( m => m.FirstName == "New" && m.LastName == "Person" ) == 1,
			"Creating a person whose name already exists asks first and saves nothing." );
		duplicate[ "ConfirmDuplicate" ] = Regex.Match( askedHtml, "name=\"ConfirmDuplicate\" value=\"([^\"]+)\"" ).Groups[ 1 ].Value;
		Check( ( await PostAsync( members + "/member", duplicate ) ).StatusCode == HttpStatusCode.Redirect && await db.Members.CountAsync( m => m.FirstName == "New" && m.LastName == "Person" ) == 2,
			"Confirming creates the second person." );
		db.Members.Remove( await db.Members.OrderByDescending( m => m.Id ).FirstAsync( m => m.FirstName == "New" && m.LastName == "Person" ) );
		await db.SaveChangesAsync();

		db.Members.Single( m => m.Id == 32 ).CreatedAt = new DateTime( 2026, 3, 4 );
		db.Members.Single( m => m.Id == 100 ).CreatedAt = new DateTime( 2025, 1, 2 );
		await db.SaveChangesAsync();
		var mergePage = WebUtility.HtmlDecode( await client.GetStringAsync( members + "/merge/32" ) );
		Check( mergePage.Contains( "was created on Mar 4, 2026" ) && mergePage.Contains( "Created Jan 2, 2025" ), "The Merge page shows the guest's and each member's created date." );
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
	var olderCreated = new DateTime( 2020, 1, 15, 9, 0, 0 );
	using ( var scope = services.CreateScope() )
	{
		var db = scope.ServiceProvider.GetRequiredService<RtcDbContext>();
		await db.Members.Where( m => m.Id == 1 ).ExecuteUpdateAsync( set => set.SetProperty( m => m.CreatedAt, olderCreated ) );
		await db.Members.Where( m => m.Id == 31 ).ExecuteUpdateAsync( set => set.SetProperty( m => m.CreatedAt, olderCreated.AddYears( 1 ) ) );
		await db.Members.Where( m => m.Id == 100 ).ExecuteUpdateAsync( set => set.SetProperty( m => m.CreatedAt, olderCreated.AddYears( 3 ) ) );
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
		var keptCreated = await db.Members.Where( m => m.Id == 100 ).Select( m => m.CreatedAt ).SingleAsync();
		Check( keptCreated == olderCreated, $"Merge keeps the earlier Created date of the two (got {keptCreated:O})." );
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
	const string newPctPath = "/admin/indoor/pct-groups/group";
	var emptyPct = await PostAsync( newPctPath, new() { [ "Input.Name" ] = "Unassigned PCT" } );
	Check( emptyPct.StatusCode == HttpStatusCode.Redirect, "A PCT group can be created without any members." );
	using ( var scope = services.CreateScope() )
	{
		var db = scope.ServiceProvider.GetRequiredService<RtcDbContext>();
		var group = await db.PctGroups.Include( g => g.Members ).SingleAsync( g => g.Name == "Unassigned PCT" );
		Check( group.Members.Count == 0 && group.SiteId == 1, "An empty PCT group saves at the selected site." );
	}
	var invalidPct = await PostAsync( newPctPath, new() { ["Input.Name"] = "Invalid PCT", ["Input.MemberIds[0]"] = "100", ["Input.MemberIds[1]"] = "102" } );
	Check( invalidPct.StatusCode == HttpStatusCode.OK && WebUtility.HtmlDecode( await invalidPct.Content.ReadAsStringAsync() ).Contains( "You cannot save 'Invalid PCT' because Outdoor Only has no Indoor membership. Remove them from the group or give them a membership, then try again." ), "A forged other-site member is refused by name." );
	int flagId;
	using ( var scope = services.CreateScope() )
	{
		var db = scope.ServiceProvider.GetRequiredService<RtcDbContext>();
		var flagGroup = new PctGroup { SiteId = 1, Name = "Flag fixture", Members = [ new() { MemberId = 100 }, new() { MemberId = 102 } ] };
		db.PctGroups.Add( flagGroup );
		await db.SaveChangesAsync();
		flagId = flagGroup.Id;
	}
	var flagPath = $"/admin/indoor/pct-groups/group/{flagId}";
	var flagPage = await client.GetStringAsync( flagPath );
	Check( flagPage.Contains( "No Indoor membership" ) && Regex.IsMatch( WebUtility.HtmlDecode( flagPage ), "The following group member has no membership[.][^<]*come back when finished[.]</p>.*?<li data-pct-warning-for=\"102\">Outdoor Only · <a href=\"/admin/club/members/member/102\"[^>]*>Add Membership</a>", RegexOptions.Singleline ),
		"The PCT editor flags a listed person with no membership at the site and warns before anything is edited." );
	var flagFields = new Dictionary<string, string> { ["Input.Name"] = "Flag fixture", ["Input.MemberIds[0]"] = "100", ["Input.MemberIds[1]"] = "102" };
	var flagRefused = await PostAsync( flagPath, flagFields );
	Check( flagRefused.StatusCode == HttpStatusCode.OK && WebUtility.HtmlDecode( await flagRefused.Content.ReadAsStringAsync() ).Contains( "You cannot save 'Flag fixture' because Outdoor Only has no Indoor membership." ), "Saving a group with a flagged person is refused, not silently trimmed." );
	using ( var scope = services.CreateScope() )
	{
		var db = scope.ServiceProvider.GetRequiredService<RtcDbContext>();
		Check( await db.PctGroupMembers.CountAsync( m => m.PctGroupId == flagId ) == 2, "A refused PCT save leaves the group's members untouched." );
	}
	flagFields[ "Input.MemberIds[1]" ] = "101";
	Check( ( await PostAsync( flagPath, flagFields ) ).StatusCode == HttpStatusCode.Redirect, "Removing the flagged person lets the group save." );
	using ( var scope = services.CreateScope() )
	{
		var db = scope.ServiceProvider.GetRequiredService<RtcDbContext>();
		db.PctGroups.Remove( await db.PctGroups.SingleAsync( g => g.Id == flagId ) );
		await db.SaveChangesAsync();
	}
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
		var html = await client.GetStringAsync( path );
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

	var fullPage = await client.GetStringAsync( path );
	Check( fullPage.Contains( "data-membership-primary" ) && fullPage.Contains( "data-household-table" ), "Full mode reveals the preserved household." );
	var fullFields = new Dictionary<string, string>
	{
		["FullMembership"] = "true", ["Input.FirstName"] = "Simple", ["Input.LastName"] = "Primary",
		["Input.Memberships[0].DueId"] = "2", ["Input.Memberships[0].PrimaryMemberId"] = "0", ["Input.Memberships[0].NoCharge"] = "true",
		["Input.Memberships[1].DueId"] = "", ["Input.Memberships[1].PrimaryMemberId"] = ""
	};
	Check( ( await PostAsync( path, fullFields ) ).StatusCode == HttpStatusCode.Redirect, "The full editor saves the household after a simple-form save." );
	db.ChangeTracker.Clear();
	Check( ( await db.Memberships.SingleAsync( m => m.MemberId == parentId ) ).IsPrimary, "A full form preserves the primary without simple Member checkboxes." );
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
	await SaveFixtureAsync( db );
	var before = await db.BookingPlayers.AsNoTracking().Where( p => p.BookingId == booking.Id )
		.Select( p => new { p.Id, p.MemberId, p.Name, p.IsMember, p.GuestFeeCents, p.PaidBy } ).OrderBy( p => p.Id ).ToListAsync();
	var conflict = await PostAsync( $"/admin/club/members/merge/{duplicate.Id}", new() { ["MemberId"] = created.Id.ToString( CultureInfo.InvariantCulture ) } );
	Check( conflict.StatusCode == HttpStatusCode.OK && ( await conflict.Content.ReadAsStringAsync() ).Contains( "Both people appear on the same booking" ), "Hard merge refuses same-booking duplicates." );
	var after = await db.BookingPlayers.AsNoTracking().Where( p => p.BookingId == booking.Id )
		.Select( p => new { p.Id, p.MemberId, p.Name, p.IsMember, p.GuestFeeCents, p.PaidBy } ).OrderBy( p => p.Id ).ToListAsync();
	Check( before.SequenceEqual( after ) && await db.Members.AnyAsync( m => m.Id == duplicate.Id ), "A refused merge changes neither people nor booking snapshots." );
	Console.WriteLine( "PASS: full and simple membership form persistence and hard-merge conflict handling." );

	async Task<HttpResponseMessage> PostAsync( string url, Dictionary<string, string> values )
	{
		var html = await client.GetStringAsync( url );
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

static class Mail
{
	public static EmailOutbox Outbox { get; set; } = null!;
	public static List<string> Sent { get; } = [];
}

sealed class NoEmail : IEmailSender
{
	public Task SendAsync( string to, string subject, string body, CancellationToken cancellationToken, string? bcc = null, string? html = null, string? toName = null )
	{
		Mail.Sent.Add( to );
		return Task.CompletedTask;
	}
}

sealed class VerificationAuth( IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder ) : AuthenticationHandler<AuthenticationSchemeOptions>( options, logger, encoder )
{
	protected override Task<AuthenticateResult> HandleAuthenticateAsync()
	{
		var role = Request.Headers["X-Verify-Role"].FirstOrDefault() ?? "Admin";
		if ( role == "Anonymous" ) return Task.FromResult( AuthenticateResult.NoResult() );
		var identity = new ClaimsIdentity( [ new( ClaimTypes.Name, "Verification" ), new( ClaimTypes.Email, Request.Headers["X-Verify-Email"].FirstOrDefault() ?? "verify@example.test" ), new( ClaimTypes.Role, role ) ], Scheme.Name );
		if ( Request.Headers.ContainsKey( "X-Verify-Shared" ) ) identity.AddClaim( new( StaffPrincipal.SharedClaim, "true" ) );
		return Task.FromResult( AuthenticateResult.Success( new AuthenticationTicket( new ClaimsPrincipal( identity ), Scheme.Name ) ) );
	}
}

file sealed class StaticOptions( RtcOptions value ) : IOptionsMonitor<RtcOptions>
{
	public RtcOptions CurrentValue => value;
	public RtcOptions Get( string? name ) => value;
	public IDisposable? OnChange( Action<RtcOptions, string?> listener ) => null;
}
