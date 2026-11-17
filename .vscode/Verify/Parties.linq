<Query Kind="Statements">
  <Reference Relative="..\..\src\Rtc.Web\bin\Debug\net10.0\Rtc.Web.dll">C:\BTR\OpenSource\RTC\src\Rtc.Web\bin\Debug\net10.0\Rtc.Web.dll</Reference>
  <NuGetReference Version="10.0.15">Microsoft.EntityFrameworkCore.Sqlite</NuGetReference>
  <Namespace>Microsoft.EntityFrameworkCore</Namespace>
  <Namespace>Rtc.Web.Data</Namespace>
</Query>

// Compare with the old Parties / Rentals page (/rtc/Schedules/Parties). The text is the approved rewrite; Site rental $150 is a placeholder.
var db = new RtcDbContext( new DbContextOptionsBuilder<RtcDbContext>().UseSqlite( RtcDbContext.ConnectionString( @"C:\BTR.Databases\RTC" ) ).Options );

string Money( int? cents ) => cents is null ? "" : cents % 100 == 0 ? $"${cents / 100}" : $"${cents / 100m:0.00}";

foreach ( var service in db.Services.AsNoTracking().Where( s => s.Code == "parties" || s.Code == "birthdays" ).OrderBy( s => s.Sort ).ToList() )
{
	new { service.Title, service.Active, Text = Util.WithStyle( service.Body, "white-space: pre-wrap" ) }.Dump( "Service" );

	foreach ( var group in db.PriceGroups.AsNoTracking().Where( g => g.ServiceId == service.Id ).OrderBy( g => g.Sort ).ToList() )
	{
		db.PriceItems.AsNoTracking().Where( p => p.PriceGroupId == group.Id ).OrderBy( p => p.Sort ).AsEnumerable()
			.Select( p => new { p.Label, Price = Money( p.PriceCents ), p.Note } )
			.Dump( $"Prices: {group.Name}" );
	}
}
