<Query Kind="Statements">
  <Reference Relative="..\..\src\bin\Debug\net10.0\Rtc.Web.dll">C:\BTR\OpenSource\RTC\src\bin\Debug\net10.0\Rtc.Web.dll</Reference>
  <NuGetReference Version="10.0.15">Microsoft.EntityFrameworkCore.Sqlite</NuGetReference>
  <Namespace>Microsoft.EntityFrameworkCore</Namespace>
  <Namespace>Rtc.Web.Data</Namespace>
</Query>

// Compare with the old Events page (/rtc/Events). Text and two titles are approved rewrites; check the facts.
var db = new RtcDbContext( new DbContextOptionsBuilder<RtcDbContext>().UseSqlite( RtcDbContext.ConnectionString( @"C:\BTR.Databases\RTC" ) ).Options );

string Date( DateOnly? date ) => date?.ToString( "ddd, MMM d, yyyy" ) ?? "—";
string When( DateOnly? first, DateOnly? last ) => first is null ? "—" : first == last ? Date( first ) : $"{Date( first )} – {Date( last )}";

db.EventOccurrences.AsNoTracking()
	.Include( o => o.Event ).ThenInclude( e => e.Site ).Include( o => o.EntryFormDocument )
	.OrderBy( o => o.FirstDate ).AsEnumerable()
	.Select( o => new
	{
		o.Event.Title,
		Recurring = o.Event.IsRecurring,
		o.Event.Who,
		When = When( o.FirstDate, o.LastDate ),
		Where = o.Event.Site?.Name ?? o.Event.LocationText ?? "—",
		EntryForm = o.EntryFormDocument is { } form ? $"/documents/{form.FileName}" : "",
		EntryDeadline = Date( o.EntryDeadline ),
		Cost = o.CostText,
		Text = Util.WithStyle( o.Body, "white-space: pre-wrap" )
	} )
	.Dump( "Events (one row per occurrence)" );
