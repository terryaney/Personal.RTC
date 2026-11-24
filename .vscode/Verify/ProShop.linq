<Query Kind="Statements">
  <Reference Relative="..\..\src\bin\Debug\net10.0\Rtc.Web.dll">C:\BTR\OpenSource\RTC\src\bin\Debug\net10.0\Rtc.Web.dll</Reference>
  <NuGetReference Version="10.0.15">Microsoft.EntityFrameworkCore.Sqlite</NuGetReference>
  <Namespace>Microsoft.EntityFrameworkCore</Namespace>
  <Namespace>Rtc.Web.Data</Namespace>
</Query>

// Compare with the old Pro Shop page (/rtc/Facilities/ProShop): the Strings section and the carousel.
var db = new RtcDbContext( new DbContextOptionsBuilder<RtcDbContext>().UseSqlite( RtcDbContext.ConnectionString( @"C:\BTR.Databases\RTC" ) ).Options );

string Money( int? cents ) => cents is null ? "" : cents % 100 == 0 ? $"${cents / 100}" : $"${cents / 100m:0.00}";

var groups = db.PriceGroups.AsNoTracking().Include( g => g.Site ).Where( g => g.Code == null ).OrderBy( g => g.Site.Code ).ThenBy( g => g.Sort ).ToList();
var items = db.PriceItems.AsNoTracking().Where( p => p.PriceGroup.Code == null ).ToList();

foreach ( var group in groups )
{
	items.Where( p => p.PriceGroupId == group.Id ).OrderBy( p => p.Sort )
		.Select( p => new { p.Label, Price = Money( p.PriceCents ), p.Note } )
		.Dump( $"{group.Site.Name}: {group.Name}" );
}

db.Photos.AsNoTracking().Where( p => p.List == PhotoList.Shop && p.Active ).OrderBy( p => p.SiteId ).ThenBy( p => p.Sort )
	.Select( p => new { Site = p.Site!.Name, p.MediaFile.FilePath, p.MediaFile.Caption } )
	.Dump( "Shop photos (the old page's carousel)" );
