<Query Kind="Statements">
  <Reference Relative="..\..\src\Rtc.Web\bin\Debug\net10.0\Rtc.Web.dll">C:\BTR\OpenSource\RTC\src\Rtc.Web\bin\Debug\net10.0\Rtc.Web.dll</Reference>
  <NuGetReference Version="10.0.15">Microsoft.EntityFrameworkCore.Sqlite</NuGetReference>
  <Namespace>Microsoft.EntityFrameworkCore</Namespace>
  <Namespace>Rtc.Web.Data</Namespace>
</Query>

// Compare with an old program page (/rtc/Schedules/Program/{id}/{location}). Set the family code and site below; variant rows (JD Evening, Saturday) show together.
var code = "junior-jd";
var siteCode = "outdoor";

var db = new RtcDbContext( new DbContextOptionsBuilder<RtcDbContext>().UseSqlite( RtcDbContext.ConnectionString( @"C:\BTR.Databases\RTC" ) ).Options );

string Money( int? cents ) => cents is null ? "—" : cents % 100 == 0 ? $"${cents / 100}" : $"${cents / 100m:0.00}";
string Date( DateOnly? date ) => date?.ToString( "dddd, MMMM d, yyyy" ) ?? "—";
string Range( DateRange r ) => r.First == r.Last ? $"{r.First:M/d/yyyy}" : $"{r.First:M/d/yyyy} – {r.Last:M/d/yyyy}";
string Time( TimeOnly t ) => t.ToString( "h:mmtt" ).ToLowerInvariant();

var programs = db.SitePrograms.AsNoTracking()
	.Include( p => p.ProgramFamily )
	.Where( p => p.ProgramFamily.Code == code && p.Site.Code == siteCode )
	.OrderBy( p => p.Sort )
	.ToList();

db.SitePrograms.AsNoTracking().Where( p => p.ProgramFamily.Code == code ).Select( p => new { Site = p.Site.Code, p.Variant } ).ToList()
	.Dump( "Rows paired by this family (the Indoor/Outdoor toggle)" );

foreach ( var program in programs )
{
	var heading = program.Variant is null ? program.Name : $"{program.Name} ({program.Variant})";

	new
	{
		Group = program.ProgramFamily.Group.ToString(),
		Lede = Util.WithStyle( program.Lede, "white-space: pre-wrap" ),
		Levels = program.Levels.Select( l => new { l.Name, l.Key, Description = Util.WithStyle( l.Description, "white-space: pre-wrap" ) } )
	}.Dump( $"{heading}: description" );

	new
	{
		Cost = program.CostText,
		ListPrice = program.PriceCents is null ? "—" : $"{Money( program.PriceCents )} per {program.PriceUnit}",
		Registration = program.RegistrationDate is { } date ? Date( date ) : program.RegistrationText ?? "—",
		Membership = program.Membership?.ToString() ?? "—",
		program.MembershipNote
	}.Dump( $"{heading}: key facts" );

	program.Sessions.Select( s => new
	{
		s.Name,
		Dates = string.Join( " & ", s.Ranges.Select( Range ) ),
		Skips = string.Join( ", ", s.Skips.Select( Range ) ),
		s.Note
	} ).Dump( $"{heading}: sessions" );

	foreach ( var timetable in program.Timetables )
	{
		timetable.Rows.Select( r => new[] { $"{r.Label} ({string.Join( ", ", r.Days )})" }
			.Concat( r.Cells.Select( c => string.Join( "\n", c.Times.Select( t => $"{Time( t.Start )} – {Time( t.End )}" ) ) ) )
			.ToArray() )
			.Prepend( new[] { timetable.Title ?? "" }.Concat( timetable.Columns.Select( c => c.LevelKey is null ? c.Label : $"{c.Label} → {c.LevelKey}" ) ).ToArray() )
			.Dump( $"{heading}: {timetable.Title}" );
	}

	Util.WithStyle( program.Notes, "white-space: pre-wrap" ).Dump( $"{heading}: please take note" );
}
