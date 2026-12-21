using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Rtc.Import;
using Rtc.Import.Tables;

var householdsOnly = args.Contains( "--sample-households" );
var closureOnly = args.Contains( "--sample-booking-closure" );
// The Import Database task's "Create Snapshot" choice arrives as Import:Data=Snapshot; it must never reach the import, which drops the database.
const string snapshotChoice = "--Import:Data=Snapshot";
var writeSnapshot = args.Contains( "--write-program-snapshot" ) || args.Contains( snapshotChoice, StringComparer.OrdinalIgnoreCase );
var builder = Host.CreateApplicationBuilder( new HostApplicationBuilderSettings
{
	Args = [ .. args.Where( a => a is not "--sample-households" and not "--sample-booking-closure" and not "--write-program-snapshot"
		&& !a.Equals( snapshotChoice, StringComparison.OrdinalIgnoreCase ) ) ],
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
	.Validate( o => Enum.IsDefined( o.Data ), "Import:Data must be Sample, Members, Programs, None or Snapshot." )
	.Validate( o => !o.ImportsPrograms || File.Exists( o.ProgramSnapshotPath ), "Import:ProgramSnapshotPath must point to InitialImportData\\program-snapshot.json (run Create Snapshot) for Sample, Members and Programs imports." )
	.Validate( o => !o.ImportsMembers || File.Exists( o.MembersCsvPath ), "Import:MembersCsvPath must point to InitialImportData\\members.csv for Sample and Members imports." )
	.ValidateOnStart();
builder.Services.AddScoped<Importer>();

using var host = builder.Build();
using var scope = host.Services.CreateScope();
scope.ServiceProvider.GetRequiredService<Rtc.Web.Data.RtcDbContext>().AuditExempt = true;

if ( writeSnapshot )
{
	var options = host.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<ImportOptions>>().Value;
	var dataPath = host.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<Rtc.Web.Configuration.RtcOptions>>().Value.DataPath;
	await ProgramSnapshot.WriteAsync( scope.ServiceProvider.GetRequiredService<Rtc.Web.Data.RtcDbContext>(), Path.Combine( dataPath, "rtc.db" ), options.ProgramSnapshotPath, CancellationToken.None );
}
else if ( closureOnly )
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
