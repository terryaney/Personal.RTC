using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Rtc.Web.Pages.Admin.Employees;
using Rtc.Web.Pages.Courts;

namespace Rtc.Web.Pages.Admin.Accounting;

/// <summary>Teaching staff logged, together with private lessons, which come from their bookings.</summary>
public sealed class TeachingReportModel( RtcDbContext db, TimeProvider time, IOptionsMonitor<RtcOptions> options ) : ReportModel<TeachingEntry>( db, time, options )
{
	private readonly PrivateLessons lessons = new( db, options );
	private Dictionary<int, string> lessonSites = [];

	public override string FilterPage => "/Admin/Accounting/Teaching";
	protected override string FileName => "teaching-hours";

	protected override IReadOnlyList<(string Name, Func<TeachingEntry, string?> Cell)> Columns { get; } =
	[
		( "Time", t => SiteHours.Clock( t.Start ) ),
		( "Type", t => t.Kind.ToString() ),
		( "Class", TeachingLog.Title ),
		( "Players", t => t.Players ),
		( "Courts", t => t.Courts ),
		( "Minutes", t => t.Minutes.ToString( CultureInfo.InvariantCulture ) ),
		( "Class Minutes", t => t.ClassMinutes?.ToString( CultureInfo.InvariantCulture ) ),
		( "Hours", t => TeachingLog.Hours( t.Minutes ) ),
		( "Note", t => t.Note )
	];

	public Task<IActionResult> OnPostSaveAsync( string? id, [FromBody] TeachingLog.RowInput? input ) =>
		input is null ? Task.FromResult<IActionResult>( BadRequest() )
			: SaveAsync( id, entry => SaveEntryAsync( entry, input ), entry => Processing.IsLesson( entry ) ? "Lesson saved as processed." : "Row saved." );

	private async Task<IReadOnlyList<LogProblem>> SaveEntryAsync( TeachingEntry entry, TeachingLog.RowInput input )
	{
		if ( Processing.IsLesson( entry ) && entry.ProcessedAt is null ) Processing.Mark( Db, entry, Me, Now );
		try
		{
			return await TeachingLog.SaveRowAsync( Db, Me, entry, input, Now, accounting: true );
		}
		catch ( DbUpdateException e ) when ( Processing.IsDuplicate( e ) )
		{
			return [ new( null, StaffLog.Changed ) ];
		}
	}

	protected override async Task<IReadOnlyList<TeachingEntry>> EntriesAsync( DateOnly first, DateOnly last, bool track )
	{
		var logged = await Db.TeachingEntries.AsTracking( track ? QueryTrackingBehavior.TrackAll : QueryTrackingBehavior.NoTracking )
			.Where( t => t.Date >= first && t.Date <= last ).ToListAsync();
		return [ .. logged.Concat( await lessons.UnprocessedAsync( first, last, Now ) )
			.OrderByDescending( t => t.Date ).ThenByDescending( t => t.Start ).ThenBy( t => t.StaffName, StringComparer.OrdinalIgnoreCase ).ThenBy( t => t.BookingId ).ThenBy( t => t.Id ) ];
	}

	protected override Task<TeachingEntry?> FindAsync( string key ) => key.StartsWith( 'b' ) && int.TryParse( key.AsSpan( 1 ), out var booking )
		? LessonAsync( booking )
		: base.FindAsync( key );

	private async Task<TeachingEntry?> LessonAsync( int booking ) =>
		await Db.TeachingEntries.SingleOrDefaultAsync( t => t.BookingId == booking && t.Kind == TeachingKind.Private )
			?? await lessons.UnprocessedAsync( booking, Now );

	protected override async Task LoadPageAsync()
	{
		var ids = Rows.Where( Processing.IsLesson ).Select( r => r.BookingId ).OfType<int>().ToList();
		lessonSites = await Db.Bookings.Where( b => ids.Contains( b.Id ) ).Select( b => new { b.Id, b.Site.Code } ).ToDictionaryAsync( b => b.Id, b => b.Code );
	}

	protected override RowMenu.Link? BookingOf( TeachingEntry row )
	{
		if ( !Processing.IsLesson( row ) ) return null;

		var off = row.BookingId is null ? "This lesson's booking was deleted." : !User.MakesBookings() ? "This needs the Bookings role." : null;
		var url = off is null ? QueryHelpers.AddQueryString( Url.Content( WeekStrip.Path( lessonSites[ row.BookingId!.Value ], row.Date, Today, CourtsModel.ScheduleView ) ), "booking", $"{row.BookingId}" ) : "";
		return new( "Open Booking", url, "admin-i-external", NewTab: true, DisabledTip: off );
	}

	protected override Loss? Loses( TeachingEntry row )
	{
		if ( !Processing.IsLesson( row ) ) return null;
		if ( row.BookingId is null ) return new( "This lesson's booking was deleted, so clearing Processed removes the row.", "Clear and Remove" );

		string?[] changes = [ row.Minutes == row.ClassMinutes ? null : $"{row.Minutes} of {row.ClassMinutes} minutes", row.Note is null ? null : "the note" ];
		var lost = string.Join( " and ", changes.Where( c => c is not null ) );
		return lost == "" ? null : new( $"This deletes the changes to this lesson ({lost}) and goes back to its booking.", "Clear Processed" );
	}

	protected override int? Minutes( TeachingEntry row ) => row.Minutes;
	protected override string RowName( TeachingEntry row ) => $"{TeachingLog.Title( row )} on {row.Date:ddd, MMM d}, {SiteHours.Clock( row.Start )}";
}
