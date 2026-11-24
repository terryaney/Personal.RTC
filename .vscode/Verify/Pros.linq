<Query Kind="Statements">
  <Reference Relative="..\..\src\bin\Debug\net10.0\Rtc.Web.dll">C:\BTR\OpenSource\RTC\src\bin\Debug\net10.0\Rtc.Web.dll</Reference>
  <NuGetReference Version="10.0.15">Microsoft.EntityFrameworkCore.Sqlite</NuGetReference>
  <Namespace>Microsoft.EntityFrameworkCore</Namespace>
  <Namespace>Rtc.Web.Data</Namespace>
</Query>

// Compare with the old Pros page (/rtc/Pros/Index) and each profile page (/rtc/Pros/{Last}.{First}).
var dataPath = @"C:\BTR.Databases\RTC";
var db = new RtcDbContext( new DbContextOptionsBuilder<RtcDbContext>().UseSqlite( RtcDbContext.ConnectionString( dataPath ) ).Options );

foreach ( var pro in db.Pros.AsNoTracking().Include( p => p.Photo ).Where( p => !p.IsDeleted ).OrderBy( p => p.Sort ).ToList() )
{
	new
	{
		Photo = pro.Photo is null ? (object)"—" : Util.Image( Path.Combine( dataPath, pro.Photo.FilePath ), Util.ScaleMode.ResizeTo( 160 ) ),
		pro.Slug,
		pro.Role,
		pro.Active,
		pro.Birthplace,
		pro.Resides,
		pro.Education,
		AtRtcSince = pro.StartYear,
		Profile = Util.WithStyle( pro.Bio, "white-space: pre-wrap" )
	}.Dump( $"{pro.Sort}. {pro.Name}" );
}
