<Query Kind="Statements">
  <Reference Relative="..\..\src\Rtc.Web\bin\Debug\net10.0\Rtc.Web.dll">C:\BTR\OpenSource\RTC\src\Rtc.Web\bin\Debug\net10.0\Rtc.Web.dll</Reference>
  <NuGetReference Version="10.0.15">Microsoft.EntityFrameworkCore.Sqlite</NuGetReference>
  <Namespace>Microsoft.EntityFrameworkCore</Namespace>
  <Namespace>Rtc.Web.Data</Namespace>
</Query>

// Compare with the old Pro Shop page (/rtc/Facilities/ProShop), Strings section.
var db = new RtcDbContext( new DbContextOptionsBuilder<RtcDbContext>().UseSqlite( RtcDbContext.ConnectionString( @"C:\BTR.Databases\RTC" ) ).Options );

string Money( int? cents ) => cents is null ? "" : cents % 100 == 0 ? $"${cents / 100}" : $"${cents / 100m:0.00}";

var items = db.PriceItems.AsNoTracking().Include( p => p.Site ).OrderBy( p => p.Site.Code ).ThenBy( p => p.Sort ).ToList();

foreach ( var group in items.GroupBy( p => new { Site = p.Site.Name, p.Group } ) )
{
	group.Select( p => new { p.Label, Price = Money( p.PriceCents ), p.Note } )
		.Dump( $"{group.Key.Site}: {group.Key.Group}" );
}
