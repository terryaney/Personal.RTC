using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Rtc.Import.Report;
using Rtc.Import.Source;
using Rtc.Import.Tables;
using Rtc.Web.Configuration;
using Rtc.Web.Infrastructure;

namespace Rtc.Import;

public sealed class Importer( RtcDbContext db, IOptions<RtcOptions> rtcOptions, IOptions<ImportOptions> importOptions )
{
	public async Task<string> RunAsync( CancellationToken cancellationToken )
	{
		var dataPath = rtcOptions.Value.DataPath;
		var sourcePath = importOptions.Value.SourcePath;

		var source = await RtcSettings.LoadAsync( sourcePath, cancellationToken );
		var report = new ImportReport( sourcePath, Path.Combine( dataPath, "rtc.db" ) );

		Directory.CreateDirectory( dataPath );
		await db.Database.EnsureDeletedAsync( cancellationToken );
		BrochureDrafts.DeleteAll( dataPath );
		await db.Database.EnsureCreatedAsync( cancellationToken );

		var mediaPath = Path.Combine( dataPath, "media" );
		if ( Directory.Exists( mediaPath ) )
		{
			Directory.Delete( mediaPath, recursive: true );
		}

		var sites = SiteSeed.Seed( db, report );
		CourtSeed.Seed( sites, db, report );
		var rates = CourtRateSeed.Seed( sites, db, report );
		SiteImport.Import( source, sites, rates, db, report );
		SiteDetailsImport.Import( importOptions.Value.PagesPath, sites, report );
		var seasons = SiteSeasonImport.Import( source, sites, db, report );
		SeasonHoursImport.Import( seasons, db, report );
		MembershipDueImport.Import( source, sites, db, report );
		var priceGroups = PriceGroupSeed.Seed( source, sites, db, report );
		PriceItemImport.Import( source, priceGroups, db, report );
		var documents = DocumentImport.Import( importOptions.Value.DocumentsPath, dataPath, sites, db, report );
		var events = EventImport.Import( source, sites, documents, db, report );
		var prosByPhoto = ProImport.Import( importOptions.Value.PagesPath, db, report );
		var media = MediaImport.Import( importOptions.Value.ImagesPath, importOptions.Value.PagesPath, importOptions.Value.ProPhotosPath, dataPath, sites, priceGroups, prosByPhoto, db, report );
		UpdateImport.Import( source, events, media, db, report );
		WhatsNewImport.Import( importOptions.Value.WhatsNewPhotosPath, importOptions.Value.FlyersPath, dataPath, db, report );
		SiteProgramImport.Import( source, sites, db, report );
		ClubSettingsSeed.Seed( db, report );
		PageTextSeed.Seed( sites, db, report );

		await db.SaveChangesAsync( cancellationToken );

		EventPhotoImport.Import( importOptions.Value.EventPhotosPath, dataPath, db, report );
		await db.SaveChangesAsync( cancellationToken );
		await MemberSeed.SeedTerryAsync( db, report, cancellationToken );

		if ( importOptions.Value.SampleData )
		{
			var members = MemberSeed.Seed( importOptions.Value.MembersPath, db, report );
			await db.SaveChangesAsync( cancellationToken );
			MemberSeed.SeedMemberships( members, await db.MembershipDues.ToListAsync( cancellationToken ), db );
			await db.SaveChangesAsync( cancellationToken );
			var householdMembers = await MemberSeed.SeedHouseholdsAsync( db, cancellationToken );
			report.Table( "Sample households", householdMembers, "Members added" ).Row( householdMembers );
			var groups = PctGroupSeed.Seed( members, await db.Sites.ToListAsync( cancellationToken ), db, report );
			// Must run before the sample bookings, which leave out court times the demo already holds.
			var dropInSlots = new HashSet<(int CourtId, DateOnly Date, int Slot)>();
			var demoBookings = await DropInDemo.SeedAsync( db, cancellationToken, dropInSlots );
			report.Table( "Indoor drop-in demo", null, "Program", "Source", "Schedule", "Bookings added" )
				.Row( "John's 4.5 Group (Demo)", "Indoor Live Ball Games", "Tuesday 5:30pm, Indoor Courts 4-5 through the Indoor season, Maximum Drop-Ins 8", demoBookings );
			await SampleBookingImport.ImportAsync( members, groups, dropInSlots, db, report, cancellationToken );
			await db.SaveChangesAsync( cancellationToken );
			var closureDates = await BookingClosureDemo.SeedAsync( db, cancellationToken );
			var closureReport = report.Table( "Bookings CSV demo", closureDates.Count, "Site", "Date", "Status" );
			foreach ( var date in closureDates ) closureReport.Row( "Indoor", date, "Cancelled by closure" );
			var photoDay = await PhotoUploadDemo.SeedAsync( db, cancellationToken );
			report.Table( "Photo upload demo", null, "Event", "First day" ).Row( PhotoUploadDemo.Title, photoDay );
		}

		var reportPath = Path.Combine( dataPath, "import-report.md" );
		await File.WriteAllTextAsync( reportPath, report.ToMarkdown(), cancellationToken );
		return reportPath;
	}
}
