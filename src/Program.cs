using System.Globalization;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.Extensions.Options;
using Rtc.Web.Pages.Admin;
using Rtc.Web.Pages.Admin.Forms;

// Money is typed and parsed US-style ("1,250.00") whatever the host's regional settings.
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo( "en-US" );

var builder = WebApplication.CreateBuilder( args );

var configurationDirectory = Environment.GetEnvironmentVariable( "CAMELOT_CONFIGURATION_PATH" ) ?? @"C:\BTR\GlobalConfiguration";
var configurationFile = Path.Combine( configurationDirectory, "Camelot.Secrets.json" );
builder.Configuration[ "TheKeep:SecretsPath" ] = configurationDirectory;
builder.Configuration.AddJsonFile( configurationFile, optional: true, reloadOnChange: true );
// var camelotConfiguration = ( (IConfigurationRoot) builder.Configuration ).Providers.Last();

builder.Services.AddRtcData( builder.Configuration );
builder.Services.AddRtcSignIn( builder.Configuration );
builder.Services.Configure<SmtpOptions>( builder.Configuration.GetSection( SmtpOptions.SectionName ) );
builder.Services.AddSingleton<LogEmailSender>();
builder.Services.AddSingleton<SmtpEmailSender>();
builder.Services.AddSingleton<QueuedEmailSender>();
builder.Services.AddSingleton<IEmailSender>( sp => sp.GetRequiredService<QueuedEmailSender>() );
builder.Services.AddHostedService( sp => sp.GetRequiredService<QueuedEmailSender>() );
builder.Services.AddSingleton<EmailOutbox>();
builder.Services.AddHostedService( sp => sp.GetRequiredService<EmailOutbox>() );
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<TimeProvider, PreviewClock>();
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
	options.Conventions.AddFolderApplicationModelConvention( "/Admin", model => model.Filters.Add( new Rtc.Web.Pages.Admin.Maintenance.ChecklistEditsFilter() ) );
} );

var app = builder.Build();
// Deployment diagnostic for emails falling back to "not sent": uncomment with the camelotConfiguration line above
// to log whether the worker can see Camelot.Secrets.json and whether it holds Smtp:Server.
// var smtpServerKey = $"{SmtpOptions.SectionName}:{nameof( SmtpOptions.Server )}";
// if ( string.IsNullOrWhiteSpace( app.Configuration[ smtpServerKey ] ) && app.Logger.IsEnabled( LogLevel.Warning ) )
// {
// 	var resolvedPath = Path.GetFullPath( configurationFile, app.Environment.ContentRootPath );
// 	var fileVisible = File.Exists( resolvedPath );
// 	var jsonHasSettings = camelotConfiguration.GetChildKeys( [], null ).Any();
// 	var jsonHasServerKey = camelotConfiguration.TryGet( smtpServerKey, out _ );
// 	app.Logger.LogWarning( "SMTP Server is blank. Configuration file {Path} (visible to worker {FileVisible}, JSON settings loaded {JsonHasSettings}, SMTP Server key in JSON {JsonHasServerKey})", resolvedPath, fileVisible, jsonHasSettings, jsonHasServerKey );
// }

await DataValueSchema.UpgradeAsync( app.Services.GetRequiredService<IOptions<RtcOptions>>().Value.DataPath );

app.UseStatusCodePagesWithReExecute( "/error/{0}" );
app.UseRtcMedia();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapStaticAssets();
app.MapRazorPages().WithStaticAssets();
app.MapRtcDocuments();
app.MapGet( "/courts/member-alerts", async ( RtcDbContext db, TimeProvider time ) =>
{
	var now = ClubTime.Now( time );
	return TypedResults.Ok( new Rtc.Web.Pages.Courts.MemberNotices.Poll(
		await Rtc.Web.Pages.Courts.MemberNotices.AlertsAsync( db, now ),
		await Rtc.Web.Pages.Courts.PaymentNeeded.StaffActionsTodayAsync( db, DateOnly.FromDateTime( now ) ) ) );
} )
	.RequireAuthorization( StaffPolicies.Bookings );

app.Run();
