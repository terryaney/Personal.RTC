using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Courts;

namespace Rtc.Web.Pages.Admin.Reports;

public static class BookingAuditReport
{
	/// <param name="SiteId">Null for both sites.</param>
	/// <param name="Action">Null for every action.</param>
	/// <param name="Who">Part of the account's name or email; blank for anyone.</param>
	public sealed record Filter( int? SiteId, DateOnly From, DateOnly Through, BookingAuditAction? Action, string? Who, bool Lowered );

	public static readonly IReadOnlyList<(BookingAuditAction Action, string Label)> Actions =
	[
		( BookingAuditAction.Created, "Created" ),
		( BookingAuditAction.Changed, "Changed" ),
		( BookingAuditAction.Moved, "Moved" ),
		( BookingAuditAction.Deleted, "Deleted" ),
		( BookingAuditAction.DropInAdded, "Drop-in added" ),
		( BookingAuditAction.DropInRemoved, "Drop-in removed" )
	];

	public static string Label( BookingAuditAction action ) => Actions.First( a => a.Action == action ).Label;

	/// <returns>Newest first.</returns>
	public static IQueryable<BookingAudit> Query( RtcDbContext db, Filter filter )
	{
		var from = filter.From.ToDateTime( TimeOnly.MinValue );
		var until = filter.Through.AddDays( 1 ).ToDateTime( TimeOnly.MinValue );
		var rows = db.BookingAudits.AsNoTracking().Where( a => a.ActionAt >= from && a.ActionAt < until );

		if ( filter.SiteId is { } siteId ) rows = rows.Where( a => a.SiteId == siteId );
		if ( filter.Action is { } action ) rows = rows.Where( a => a.Action == action );
		if ( filter.Lowered ) rows = rows.Where( a => a.ReducesCharge );
		if ( !string.IsNullOrWhiteSpace( filter.Who ) )
		{
			var like = $"%{filter.Who.Trim().Replace( "\\", "\\\\" ).Replace( "%", "\\%" ).Replace( "_", "\\_" )}%";
			rows = rows.Where( a => EF.Functions.Like( a.Account, like, "\\" ) );
		}

		return rows.OrderByDescending( a => a.ActionAt ).ThenByDescending( a => a.Id );
	}

	/// <returns>Every row for one booking, oldest first.</returns>
	public static IQueryable<BookingAudit> Trail( RtcDbContext db, int bookingId ) =>
		db.BookingAudits.AsNoTracking().Where( a => a.BookingId == bookingId ).OrderBy( a => a.ActionAt ).ThenBy( a => a.Id );

	/// <returns>"Tue, Dec 15, 2026" or "Tue, Dec 15, 2026 through Tue, Mar 9, 2027".</returns>
	public static string Dates( BookingAudit row ) =>
		row.ThroughDate is { } through ? $"{Day( row.Date )} through {Day( through )}" : Day( row.Date );

	/// <returns>"4pm-5:30pm".</returns>
	public static string Times( BookingAudit row ) => OpenTimes.Range( Minutes( row.Start ), Minutes( row.End ) );

	/// <returns>What the row's details say, one line each, e.g. "Pat Quinlan, Paid: none → Cash".</returns>
	public static IReadOnlyList<string> Lines( BookingAudit row ) => row.Details switch
	{
		CreatedDetails created => [
			.. created.Count > 1 ? [ $"{created.Count} dates" ] : Array.Empty<string>(),
			.. created.Players.Select( Player ),
			.. created.Fields.Select( f => $"{f.Field}: {f.After}" )
		],
		ChangedDetails changed => [
			.. changed.Count > 1 ? [ $"{changed.Count} dates changed" ] : Array.Empty<string>(),
			.. changed.Changes.Select( Change )
		],
		DeletedBookingDetails deleted => [
			.. deleted.Players.Select( Player ),
			.. deleted.BallMachines > 0 ? [ deleted.BallMachinePaid is { } paid ? $"Ball machine, paid {paid}" : "Ball machine" ] : Array.Empty<string>()
		],
		DeletedSeriesDetails series => [
			$"{series.Count} dates",
			.. series.Players.Select( Player ),
			.. series.BallMachines > 0 ? [ $"Ball machine on {series.BallMachines} {( series.BallMachines == 1 ? "date" : "dates" )}" ] : Array.Empty<string>()
		],
		DropInDetails dropIn => [ Player( dropIn.Player ), dropIn.Online ? "By the member online" : "By staff" ],
		_ => []
	};

	private static string Player( AuditPlayer player )
	{
		var parts = new List<string> { player.MemberOrGuest };
		if ( player.RateType is { } rate ) parts.Add( rate );
		if ( BookingParts.PaidSay( player.Paid, player.Payer ) is { } paid ) parts.Add( paid );

		return $"{player.Name}: {string.Join( ", ", parts )}";
	}

	private static string Change( Change change )
	{
		if ( change.Field == "Player" ) return change.Before is null ? $"Added {change.Player}: {change.After}" : $"Removed {change.Player}: {change.Before}";

		var said = $"{change.Before ?? "none"} → {change.After ?? "none"}";
		return change.Player is null ? $"{change.Field}: {said}" : $"{change.Player}, {change.Field}: {said}";
	}

	private static string Day( DateOnly date ) => date.ToString( "ddd, MMM d, yyyy", CultureInfo.InvariantCulture );

	private static int Minutes( TimeOnly time ) => time.Hour * 60 + time.Minute;
}
