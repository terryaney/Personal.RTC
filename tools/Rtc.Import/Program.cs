using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Rtc.Import;
using Rtc.Import.Tables;

var householdsOnly = args.Contains( "--sample-households" );
var closureOnly = args.Contains( "--sample-booking-closure" );
var builder = Host.CreateApplicationBuilder( new HostApplicationBuilderSettings
{
	Args = [ .. args.Where( a => a is not "--sample-households" and not "--sample-booking-closure" ) ],
	ContentRootPath = AppContext.BaseDirectory
} );

builder.Services.AddRtcData( builder.Configuration );
builder.Services.AddOptions<ImportOptions>()
	.Bind( builder.Configuration.GetSection( ImportOptions.SectionName ) )
	.PostConfigure( o => o.ResolveFrom( ImportOptions.RepositoryRoot( AppContext.BaseDirectory ) ) )
	.Validate( o => File.Exists( o.SourcePath ), "Import:SourcePath must point to rtcsettings.json." )
	.Validate( o => Directory.Exists( o.DocumentsPath ), "Import:DocumentsPath must point to .vscode\\PhotoImports\\Documents." )
	.Validate( o => Directory.Exists( Path.Combine( o.PagesPath, "Pros" ) ), "Import:PagesPath must point to .vscode\\PhotoImports\\OldSitePages." )
	.Validate( o => Directory.Exists( o.ImagesPath ), "Import:ImagesPath must point to .vscode\\PhotoImports\\SitePhotos." )
	.Validate( o => Directory.Exists( o.EventPhotosPath ), "Import:EventPhotosPath must point to Terry's event photos folder." )
	.Validate( o => Directory.Exists( o.WhatsNewPhotosPath ), "Import:WhatsNewPhotosPath must point to Terry's What's New photos folder." )
	.Validate( o => Directory.Exists( o.FlyersPath ), "Import:FlyersPath must point to Terry's event flyers folder." )
	.Validate( o => Directory.Exists( o.ProPhotosPath ), "Import:ProPhotosPath must point to the stock pro photos folder." )
	.Validate( o => Enum.IsDefined( o.Data ), "Import:Data must be Sample, Programs or None." )
	.Validate( o => o.Data != ImportData.Sample || File.Exists( o.MembersPath ), "Import:MembersPath must point to the court availability v2 prototype when Import:Data is Sample." )
	.ValidateOnStart();
builder.Services.AddScoped<Importer>();

using var host = builder.Build();
using var scope = host.Services.CreateScope();
scope.ServiceProvider.GetRequiredService<Rtc.Web.Data.RtcDbContext>().AuditExempt = true;

if ( closureOnly )
{
	await BookingClosureDemo.SeedAsync( scope.ServiceProvider.GetRequiredService<Rtc.Web.Data.RtcDbContext>(), CancellationToken.None );
	Console.WriteLine( "Demo reservations added at Indoor." );
}
else if ( householdsOnly )
{
	var added = await MemberSeed.SeedHouseholdsAsync( scope.ServiceProvider.GetRequiredService<Rtc.Web.Data.RtcDbContext>(), CancellationToken.None );
	Console.WriteLine( $"Sample households: added {added} members without replacing existing data." );
}
else
{
	var reportPath = await scope.ServiceProvider.GetRequiredService<Importer>().RunAsync( CancellationToken.None );
	Console.WriteLine( $"Import finished. Report: {reportPath}" );
}
