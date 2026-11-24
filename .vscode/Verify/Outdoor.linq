<Query Kind="Statements">
  <Reference Relative="..\..\src\bin\Debug\net10.0\Rtc.Web.dll">C:\BTR\OpenSource\RTC\src\bin\Debug\net10.0\Rtc.Web.dll</Reference>
  <NuGetReference Version="10.0.15">Microsoft.EntityFrameworkCore.Sqlite</NuGetReference>
  <Namespace>Microsoft.EntityFrameworkCore</Namespace>
  <Namespace>Rtc.Web.Data</Namespace>
</Query>

// Compare with the old Outdoor page (/rtc/Facilities/Outdoor).
var db = new RtcDbContext( new DbContextOptionsBuilder<RtcDbContext>().UseSqlite( RtcDbContext.ConnectionString( @"C:\BTR.Databases\RTC" ) ).Options );

string Money( int? cents ) => cents is null ? "—" : cents % 100 == 0 ? $"${cents / 100}" : $"${cents / 100m:0.00}";
string Date( DateOnly? date ) => date?.ToString( "dddd, MMMM d, yyyy" ) ?? "—";
string Time( TimeOnly? time ) => time?.ToString( "h:mmtt" ).ToLowerInvariant() ?? "—";

var site = db.Sites.AsNoTracking().Include( s => s.BrochureDocument ).Single( s => s.Code == "outdoor" );

new
{
	ProgramsStart = Date( site.ProgramsStart ),
	RegistrationOpens = Date( site.RegistrationOpens ),
	RegistrationCloses = Date( site.RegistrationCloses ),
	GuestFee = Money( site.GuestFeeCents ),
	Brochure = site.BrochureDocument is { } brochure ? $"{brochure.Title}: /documents/{brochure.FileName}" : "—"
}.Dump( "Season start, registration, guest fee and brochure" );

new { Address = Util.WithStyle( site.Address, "white-space: pre-wrap" ), site.Phone, site.MapUrl, HomePageSummary = site.Summary }.Dump( "Address block (Facility tab) and home page panel" );

db.Photos.AsNoTracking().Where( p => p.SiteId == site.Id && p.List == PhotoList.SitePage && p.Active ).OrderBy( p => p.Sort )
	.Select( p => new { p.MediaFile.FilePath, p.MediaFile.Caption } )
	.Dump( "Site page photos (the old page's carousel or photo)" );

var hours = db.SeasonHours.AsNoTracking().Where( h => h.Season.SiteId == site.Id ).ToList();
foreach ( var season in db.SiteSeasons.AsNoTracking().Where( s => s.SiteId == site.Id ).OrderBy( s => s.FirstDate ).ToList() )
{
	Enumerable.Range( 1, 7 ).Select( i => (DayOfWeek)( i % 7 ) )
		.Select( day => new
		{
			Day = day.ToString(),
			Hours = string.Join( ", ", hours.Where( h => h.SeasonId == season.Id && h.Weekday == day ).OrderBy( h => h.Opens ).Select( h => $"{Time( h.Opens )}–{Time( h.Closes )}" ) ) is { Length: > 0 } open ? open : "Closed"
		} )
		.Dump( $"Hours: {season.Name}, {season.FirstDate:MMM d, yyyy} – {season.LastDate:MMM d, yyyy} ({season.BallMachineCount} ball machines)" );
}

db.MembershipDues.AsNoTracking().Where( d => d.SiteId == site.Id ).OrderBy( d => d.Sort ).AsEnumerable()
	.Select( d => new { d.Label, Price = Money( d.PriceCents ), Per = d.Period.ToString() } )
	.Dump( "Season dues" );

db.Courts.AsNoTracking().Where( c => c.SiteId == site.Id ).OrderBy( c => c.Number ).AsEnumerable()
	.Select( c => $"{c.Name}{( c.Active ? "" : " (inactive)" )}" )
	.Dump( "Courts" );
