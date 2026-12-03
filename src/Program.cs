using System.Globalization;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Rtc.Web.Pages.Admin;
using Rtc.Web.Pages.Admin.Forms;

// Money is typed and parsed US-style ("1,250.00") whatever the host's regional settings.
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo( "en-US" );

var builder = WebApplication.CreateBuilder( args );

builder.Services.AddRtcData( builder.Configuration );
builder.Services.AddRtcSignIn( builder.Configuration );
builder.Services.AddSingleton<IEmailSender, LogEmailSender>();
builder.Services.AddSingleton( TimeProvider.System );
builder.Services.Configure<RouteOptions>( options =>
{
	options.SetParameterPolicy<AdminSite.RouteConstraint>( AdminSite.ConstraintName );
	options.SetParameterPolicy<AdminSite.ClubConstraint>( AdminSite.ClubConstraintName );
	options.SetParameterPolicy<AdminSite.AreaConstraint>( AdminSite.AreaConstraintName );
} );
builder.Services.AddSingleton<IPageRouteModelProvider, Rtc.Web.Pages.Admin.History.HistoryOwners.RouteProvider>();
builder.Services.AddRazorPages( options =>
{
	options.Conventions.AuthorizeFolder( "/Admin", StaffPolicies.AdminPages );
	options.Conventions.AddFolderApplicationModelConvention( "/Admin", model => model.Filters.Add( new RuleMessagesFilter() ) );
	options.Conventions.AddFolderApplicationModelConvention( "/Admin", model => model.Filters.Add( new Rtc.Web.Pages.Admin.Maintenance.ChecklistEditsFilter() ) );
} );

var app = builder.Build();

app.UseStatusCodePagesWithReExecute( "/error/{0}" );
app.UseRtcMedia();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapStaticAssets();
app.MapRazorPages().WithStaticAssets();
app.MapRtcDocuments();

app.Run();
