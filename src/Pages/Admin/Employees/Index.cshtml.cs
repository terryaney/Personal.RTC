using System.Globalization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Rtc.Web.Pages.Account;

namespace Rtc.Web.Pages.Admin.Employees;

/// <summary>The signed-in person's logs, each with its totals.</summary>
public sealed class IndexModel( RtcDbContext db, TimeProvider time, IOptionsMonitor<RtcOptions> options ) : PageModel
{
	public const string Title = "Employees";

	/// <param name="Page">Null until the log has a page.</param>
	/// <param name="ThisWeek">Monday to Sunday, as in the accounting reports.</param>
	/// <param name="NotProcessed">Every entry accounting hasn't processed, however old.</param>
	/// <param name="Open">The open desk shift, for its chip.</param>
	public sealed record Log( string Title, string? Page, string ThisWeek, string LastWeek, string NotProcessed, string? Open = null );

	private sealed record Entry( DateOnly Date, bool Processed, double Amount );

	public IReadOnlyList<Log> Logs { get; private set; } = [];

	public async Task OnGetAsync()
	{
		var email = StaffLog.Person.From( User ).Email;
		var today = ClubTime.Today( time );
		var monday = ClubTime.Monday( today );
		var from = monday.AddDays( -7 );

		var teaching = await db.TeachingEntries.AsNoTracking().Where( t => t.StaffEmail == email && t.Kind != TeachingKind.Private && ( t.Date >= from || t.ProcessedAt == null ) )
			.Select( t => new { t.Date, t.ProcessedAt, t.Minutes } ).ToListAsync();
		var shifts = await db.DeskShifts.AsNoTracking().Where( d => d.StaffEmail == email && ( d.Date >= from || d.ProcessedAt == null ) ).ToListAsync();
		var stringing = await db.StringingEntries.AsNoTracking().Where( s => s.StaffEmail == email && ( s.Date >= from || s.ProcessedAt == null ) )
			.Select( s => new { s.Date, s.ProcessedAt } ).ToListAsync();
		var open = shifts.SingleOrDefault( d => d.TimeOut is null );

		Log Summary( string title, string? page, IEnumerable<Entry> entries, Func<double, string> text, string? chip = null )
		{
			var all = entries.ToList();
			string Total( Func<Entry, bool> include ) => text( all.Where( include ).Sum( e => e.Amount ) );
			return new( title, page, Total( e => e.Date >= monday ), Total( e => e.Date >= from && e.Date < monday ), Total( e => !e.Processed ), chip );
		}

		Logs =
		[
			.. StaffPrincipal.Teaches( options.CurrentValue, User )
				? [ Summary( TeachingModel.Title, TeachingModel.PageName, teaching.Select( t => new Entry( t.Date, t.ProcessedAt is not null, t.Minutes ) ), Hours ) ]
				: Array.Empty<Log>(),
			Summary( DeskModel.Title, DeskModel.PageName,
				shifts.Select( d => new Entry( d.Date, d.ProcessedAt is not null, d.TimeOut is { } to ? ( to - d.TimeIn ).TotalMinutes : 0 ) ), Hours,
				open is null ? null : $"Started {( open.Date == today ? "" : $"{open.Date.ToString( "ddd, MMM d", CultureInfo.InvariantCulture )}, " )}{SiteHours.Clock( open.TimeIn )}, still open" ),
			Summary( StringingModel.Title, StringingModel.PageName, stringing.Select( s => new Entry( s.Date, s.ProcessedAt is not null, 1 ) ), count => count == 1 ? "1 racquet" : $"{count} racquets" )
		];
	}

	private static string Hours( double minutes ) => $"{( minutes / 60 ).ToString( "0.00", CultureInfo.InvariantCulture )} hours";
}
