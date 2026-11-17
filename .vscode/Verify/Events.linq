<Query Kind="Statements">
  <Reference Relative="..\..\src\Rtc.Web\bin\Debug\net10.0\Rtc.Web.dll">C:\BTR\OpenSource\RTC\src\Rtc.Web\bin\Debug\net10.0\Rtc.Web.dll</Reference>
  <NuGetReference Version="10.0.15">Microsoft.EntityFrameworkCore.Sqlite</NuGetReference>
  <Namespace>Microsoft.EntityFrameworkCore</Namespace>
  <Namespace>Rtc.Web.Data</Namespace>
</Query>

// Compare with the old Events page (/rtc/Events). Text and two titles are approved rewrites; check the facts.
var db = new RtcDbContext( new DbContextOptionsBuilder<RtcDbContext>().UseSqlite( RtcDbContext.ConnectionString( @"C:\BTR.Databases\RTC" ) ).Options );

string Date( DateOnly? date ) => date?.ToString( "ddd, MMM d, yyyy" ) ?? "—";
string When( DateOnly? first, DateOnly? last ) => first is null ? "—" : first == last ? Date( first ) : $"{Date( first )} – {Date( last )}";

db.Events.AsNoTracking()
	.Include( e => e.Series ).Include( e => e.Site ).Include( e => e.EntryFormDocument )
	.OrderBy( e => e.FirstDate ).AsEnumerable()
	.Select( e => new
	{
		e.Title,
		e.Who,
		When = When( e.FirstDate, e.LastDate ),
		Where = e.Site?.Name ?? e.LocationText ?? "—",
		EntryForm = e.EntryFormDocument is { } form ? $"/documents/{form.FileName}" : "",
		EntryDeadline = Date( e.EntryDeadline ),
		Cost = e.CostText,
		Text = Util.WithStyle( e.Body, "white-space: pre-wrap" ),
		Series = e.Series?.Name
	} )
	.Dump( "Events" );
