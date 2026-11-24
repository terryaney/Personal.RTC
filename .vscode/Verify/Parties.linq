<Query Kind="Statements">
  <Reference Relative="..\..\src\bin\Debug\net10.0\Rtc.Web.dll">C:\BTR\OpenSource\RTC\src\bin\Debug\net10.0\Rtc.Web.dll</Reference>
  <NuGetReference Version="10.0.15">Microsoft.EntityFrameworkCore.Sqlite</NuGetReference>
  <Namespace>Microsoft.EntityFrameworkCore</Namespace>
  <Namespace>Rtc.Web.Data</Namespace>
</Query>

// Compare with the old Parties / Rentals page (/rtc/Schedules/Parties). The text is the approved rewrite; Site rental $150 is a placeholder.
var db = new RtcDbContext( new DbContextOptionsBuilder<RtcDbContext>().UseSqlite( RtcDbContext.ConnectionString( @"C:\BTR.Databases\RTC" ) ).Options );

string Money( int? cents ) => cents is null ? "" : cents % 100 == 0 ? $"${cents / 100}" : $"${cents / 100m:0.00}";

string[] codes = [ PriceGroup.PartiesCode, PriceGroup.BirthdaysCode ];

foreach ( var group in db.PriceGroups.AsNoTracking().Where( g => codes.Contains( g.Code ) && !g.IsDeleted ).OrderBy( g => g.Sort ).ToList() )
{
	new { group.Name, group.Code, group.Key, Text = Util.WithStyle( group.Body, "white-space: pre-wrap" ) }.Dump( "Service" );

	db.PriceItems.AsNoTracking().Where( p => p.PriceGroupId == group.Id && !p.IsDeleted ).OrderBy( p => p.Sort ).AsEnumerable()
		.Select( p => new { p.Label, Price = Money( p.PriceCents ), p.Note } )
		.Dump( $"Prices: {group.Name}" );

	db.Photos.AsNoTracking().Where( p => p.PriceGroupId == group.Id && p.Active ).OrderBy( p => p.Sort )
		.Select( p => new { p.MediaFile.FilePath, p.MediaFile.Caption } )
		.Dump( $"Photos: {group.Name}" );
}
