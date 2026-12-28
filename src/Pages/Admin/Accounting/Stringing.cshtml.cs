using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Rtc.Web.Pages.Admin.Employees;

namespace Rtc.Web.Pages.Admin.Accounting;

public sealed class StringingReportModel( RtcDbContext db, TimeProvider time, IOptionsMonitor<RtcOptions> options ) : ReportModel<StringingEntry>( db, time, options )
{
	public IReadOnlyList<string> Strings { get; private set; } = [];

	public override string FilterPage => "/Admin/Accounting/Stringing";
	protected override string FileName => "racquets-strung";
	protected override bool HasHours => false;

	protected override IReadOnlyList<(string Name, Func<StringingEntry, string?> Cell)> Columns { get; } =
	[
		( "Player", s => s.PlayerName ),
		( "Racquet", s => s.Racquet ),
		( "String", s => s.String1 ),
		( "Tension", s => StringingLog.Tension( s.Tension1 ) ),
		( "Hybrid String", s => s.String2 ),
		( "Hybrid Tension", s => s.String2 is null ? null : StringingLog.Tension( s.Tension2 ?? s.Tension1 ) ),
		( "Note", s => s.Note )
	];

	public Task<IActionResult> OnPostSaveAsync( string? id, [FromBody] StringingLog.RowInput? input ) =>
		input is null ? Task.FromResult<IActionResult>( BadRequest() ) : SaveAsync( id, entry => StringingLog.SaveRowAsync( Db, Me, entry, input, Now, accounting: true ) );

	protected override async Task LoadPageAsync() => Strings = await StringingLog.ShopStringsAsync( Db );

	protected override async Task<IReadOnlyList<StringingEntry>> EntriesAsync( DateOnly first, DateOnly last, bool track ) =>
		await Db.StringingEntries.AsTracking( track ? QueryTrackingBehavior.TrackAll : QueryTrackingBehavior.NoTracking )
			.Where( s => s.Date >= first && s.Date <= last )
			.OrderByDescending( s => s.Date ).ThenByDescending( s => s.Id ).ToListAsync();

	protected override string RowName( StringingEntry row ) => $"{row.PlayerName}'s {row.Racquet} on {row.Date:ddd, MMM d}";
}
