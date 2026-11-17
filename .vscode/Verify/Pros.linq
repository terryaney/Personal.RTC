<Query Kind="Statements">
  <Reference Relative="..\..\src\Rtc.Web\bin\Debug\net10.0\Rtc.Web.dll">C:\BTR\OpenSource\RTC\src\Rtc.Web\bin\Debug\net10.0\Rtc.Web.dll</Reference>
  <NuGetReference Version="10.0.15">Microsoft.EntityFrameworkCore.Sqlite</NuGetReference>
  <Namespace>Microsoft.EntityFrameworkCore</Namespace>
  <Namespace>Rtc.Web.Data</Namespace>
</Query>

// Compare with the old Pros page (/rtc/Pros/Index) and each profile page (/rtc/Pros/{Last}.{First}).
var dataPath = @"C:\BTR.Databases\RTC";
var db = new RtcDbContext( new DbContextOptionsBuilder<RtcDbContext>().UseSqlite( RtcDbContext.ConnectionString( dataPath ) ).Options );

foreach ( var pro in db.Pros.AsNoTracking().OrderBy( p => p.Sort ).ToList() )
{
	new
	{
		Photo = pro.PhotoPath is null ? (object)"—" : Util.Image( Path.Combine( dataPath, pro.PhotoPath ), Util.ScaleMode.ResizeTo( 160 ) ),
		pro.Slug,
		pro.Role,
		pro.Active,
		IndexCard = Util.WithStyle( pro.Highlights, "white-space: pre-wrap" ),
		Profile = Util.WithStyle( pro.Bio, "white-space: pre-wrap" )
	}.Dump( $"{pro.Sort}. {pro.Name}" );
}
