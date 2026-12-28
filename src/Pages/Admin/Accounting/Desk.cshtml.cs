using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Rtc.Web.Pages.Admin.Employees;

namespace Rtc.Web.Pages.Admin.Accounting;

public sealed class DeskReportModel( RtcDbContext db, TimeProvider time, IOptionsMonitor<RtcOptions> options ) : ReportModel<DeskShift>( db, time, options )
{
	public override string FilterPage => "/Admin/Accounting/Desk";
	protected override string FileName => "desk-hours";

	protected override IReadOnlyList<(string Name, Func<DeskShift, string?> Cell)> Columns { get; } =
	[
		( "Time In", d => SiteHours.Clock( d.TimeIn ) ),
		( "Time Out", d => d.TimeOut is { } to ? SiteHours.Clock( to ) : null ),
		( "Hours", DeskLog.Hours )
	];

	public Task<IActionResult> OnPostSaveAsync( string? id, [FromBody] DeskLog.RowInput? input ) =>
		input is null ? Task.FromResult<IActionResult>( BadRequest() ) : SaveAsync( id, shift => DeskLog.SaveRowAsync( Db, Me, shift, input, Now, accounting: true ) );

	protected override async Task<IReadOnlyList<DeskShift>> EntriesAsync( DateOnly first, DateOnly last, bool track ) =>
		await Db.DeskShifts.AsTracking( track ? QueryTrackingBehavior.TrackAll : QueryTrackingBehavior.NoTracking )
			.Where( d => d.Date >= first && d.Date <= last )
			.OrderByDescending( d => d.Date ).ThenByDescending( d => d.TimeIn ).ThenBy( d => d.StaffName ).ThenBy( d => d.Id ).ToListAsync();

	protected override int? Minutes( DeskShift row ) => DeskLog.Length( row );
	protected override string? NotReadyBecause( DeskShift row ) => row.TimeOut is null ? "This shift needs a Time Out first" : null;
	protected override string? NotReadyNote => "Shift still open";
	protected override string RowName( DeskShift row ) => $"{row.Date:ddd, MMM d}, {( row.TimeOut is { } to ? $"{SiteHours.Clock( row.TimeIn )}-{SiteHours.Clock( to )}" : $"started at {SiteHours.Clock( row.TimeIn )}" )}";
}
