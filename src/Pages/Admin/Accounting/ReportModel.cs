using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Rtc.Web.Pages.Admin.Employees;

namespace Rtc.Web.Pages.Admin.Accounting;

/// <summary>What the shared filter, totals and buttons show on every accounting report.</summary>
public abstract class ReportModel( TimeProvider time ) : PageModel
{
	public const int PageSize = 50;
	public const string ThisWeek = "this";
	public const string LastWeek = "last";
	public const string Custom = "custom";

	/// <param name="Key">The staff email, or what stands in for it on a private lesson.</param>
	public sealed record Person( string Key, string Name );

	/// <param name="Disabled">Why the row can't be processed; null when it can.</param>
	/// <param name="Loses">What clearing the row deletes; null when nothing.</param>
	public sealed record Tick( string Key, bool On, string Label, string? Disabled, Loss? Loses );

	public sealed record Loss( string Confirm, string Button );

	/// <summary>Whose rows show; empty for everyone.</summary>
	[BindProperty( SupportsGet = true )]
	public string[] Staff { get; set; } = [];

	// Nullable, or a missing period would fail the implicit Required check.
	[BindProperty( SupportsGet = true )]
	public string? Period { get; set; } = LastWeek;

	[BindProperty( SupportsGet = true )]
	public DateOnly? From { get; set; }

	[BindProperty( SupportsGet = true )]
	public DateOnly? To { get; set; }

	[BindProperty( SupportsGet = true, Name = "p" )]
	public int PageNumber { get; set; } = 1;

	public abstract string PageName { get; }
	public DateTime Now { get; } = ClubTime.Now( time );
	public DateOnly Today => DateOnly.FromDateTime( Now );

	public IReadOnlyList<Person> People { get; protected set; } = [];
	public int Total { get; protected set; }

	/// <summary>Minutes for the whole filter; null for a report without hours.</summary>
	public int? TotalMinutes { get; protected set; }
	public int Processed { get; protected set; }

	/// <summary>Rows Make All Processed would mark.</summary>
	public int Ready { get; protected set; }
	public int NotReady => Total - Processed - Ready;

	/// <summary>Changes whenever any row of the filter does.</summary>
	public string Stamp { get; protected set; } = "";

	public DateOnly First => Period switch { ThisWeek => ClubTime.Monday( Today ), Custom => From ?? ClubTime.Monday( Today ).AddDays( -7 ), _ => ClubTime.Monday( Today ).AddDays( -7 ) };
	public DateOnly Last => Period == Custom ? To ?? First.AddDays( 6 ) : First.AddDays( 6 );

	/// <summary>Why the filter can't run; null when it can.</summary>
	public string? Problem => Period != Custom ? null
		: From is null || To is null ? "Choose both dates, From and To."
		: To < From ? "The To date must be on or after the From date." : null;

	public int Pages => Math.Max( 1, (int)Math.Ceiling( Total / (double)PageSize ) );
	public ListPaging Paging => new( PageNumber, Pages, PageNumber > 1 ? FilterUrl( PageNumber - 1 ) : null, PageNumber < Pages ? FilterUrl( PageNumber + 1 ) : null );

	/// <summary>Make All Processed's question, then what it leaves out.</summary>
	public (string Question, string Details) AllConfirm
	{
		get
		{
			var pages = Pages == 1 ? "on 1 page" : $"across {Pages} pages";
			var rows = Ready == Total ? Count( Ready, "row" ) : Count( Ready, "unprocessed row" );
			string?[] details =
			[
				Processed == 0 ? null : Processed == 1 ? "1 row is already processed." : $"{Processed} rows are already processed.",
				NotReady == 0 ? null : NotReady == 1 ? "1 shift has no Time Out and will be skipped." : $"{NotReady} shifts have no Time Out and will be skipped.",
				"Staff can't change a row once it's processed."
			];
			return ( $"Mark {( Ready == 1 ? "" : "all " )}{rows} {pages} as processed?", string.Join( " ", details.Where( d => d is not null ) ) );
		}
	}

	/// <returns>The page's URL with this filter.</returns>
	public string FilterUrl( int page, string? handler = null, object? key = null )
	{
		var custom = Period == Custom;
		return Url.Page( PageName, handler, new
		{
			staff = Staff.Length == 0 ? null : Staff,
			period = Period == LastWeek ? null : Period,
			from = custom && From is { } from ? $"{from:yyyy-MM-dd}" : null,
			to = custom && To is { } to ? $"{to:yyyy-MM-dd}" : null,
			p = page == 1 ? (int?)null : page,
			id = key
		} )!;
	}

	public static string Count( int number, string noun ) => $"{number:N0} {noun}{( number == 1 ? "" : "s" )}";
}

/// <summary>A report on one staff log: filtered, paged, downloaded and marked processed.</summary>
public abstract class ReportModel<T>( RtcDbContext db, TimeProvider time, IOptionsMonitor<RtcOptions> options ) : ReportModel( time ) where T : StaffLogEntry
{
	private const string RowsChanged = "Some rows changed after this page loaded, so nothing was marked. The list below is current.";
	private const string StillProcessed = "That row is processed, so it can't be deleted. Clear Processed first.";

	protected RtcDbContext Db => db;
	protected StaffLog.Person Me => StaffLog.Person.From( User );

	/// <summary>The rows on this page.</summary>
	public IReadOnlyList<T> Rows { get; private set; } = [];

	/// <summary>The download's file name, before its dates.</summary>
	protected abstract string FileName { get; }

	/// <summary>The download's columns between Staff and Processed.</summary>
	protected abstract IReadOnlyList<(string Name, Func<T, string?> Cell)> Columns { get; }

	/// <returns>Everyone's rows from <paramref name="first"/> to <paramref name="last"/>, newest first.</returns>
	protected abstract Task<IReadOnlyList<T>> EntriesAsync( DateOnly first, DateOnly last, bool track );

	/// <returns>Null when the row has no hours.</returns>
	protected virtual int? Minutes( T row ) => null;
	protected virtual bool HasHours => true;

	/// <returns>Why the row can't be processed; null when it can.</returns>
	protected virtual string? NotReadyBecause( T row ) => null;
	/// <summary><see cref="NotReadyBecause"/> in a few words, for the row's menu.</summary>
	protected virtual string? NotReadyNote => null;
	protected virtual Loss? Loses( T row ) => null;
	protected abstract string RowName( T row );

	protected virtual Task LoadPageAsync() => Task.CompletedTask;

	/// <param name="key">What <see cref="Key"/> gave the row.</param>
	protected virtual Task<T?> FindAsync( string key ) =>
		int.TryParse( key, out var id ) ? db.Set<T>().SingleOrDefaultAsync( e => e.Id == id ) : Task.FromResult<T?>( null );

	public static string Key( T row ) => row is TeachingEntry { BookingId: { } booking } && Processing.IsLesson( row ) ? $"b{booking}" : $"{row.Id}";

	public Tick TickOf( T row ) => new( Key( row ), row.ProcessedAt is not null, $"{row.StaffName}, {RowName( row )}", NotReadyBecause( row ), row.ProcessedAt is null ? null : Loses( row ) );

	public RowMenu Menu( T row )
	{
		var name = $"{row.StaffName}, {RowName( row )}";
		var processed = row.ProcessedAt is not null;
		var mark = processed ? new RowMenu.ScriptAction( "Clear Processed", "processed", "admin-i-undo" )
			: new RowMenu.ScriptAction( "Mark Processed", "processed", "admin-i-circle-check", NotReadyBecause( row ), NotReadyNote );
		return new RowMenu( name, "#edit", Script: mark, Links: BookingOf( row ) is { } booking ? [ booking ] : null,
			Actions: Processing.IsLesson( row ) ? null
				: [ new( "Delete", FilterUrl( PageNumber, "Delete", row.Id ), "rtc-i-trash", $"Delete {name}? This can't be undone.", "Delete This Row?", "Delete", Danger: true, DisabledTip: processed ? "Clear Processed first." : null ) ] );
	}

	/// <returns>The menu's link to the booking the row is read from; null when it has none.</returns>
	protected virtual RowMenu.Link? BookingOf( T row ) => null;

	public async Task<IActionResult> OnGetAsync()
	{
		if ( !Valid() || PageNumber < 1 ) return BadRequest();

		var rows = await LoadAsync( track: false );
		if ( PageNumber > Pages ) return LocalRedirect( FilterUrl( Pages ) );

		Rows = [ .. rows.Skip( ( PageNumber - 1 ) * PageSize ).Take( PageSize ) ];
		await LoadPageAsync();
		return Page();
	}

	public async Task<IActionResult> OnGetCsvAsync()
	{
		if ( !Valid() || Problem is not null ) return BadRequest();

		var rows = await LoadAsync( track: false );
		return new CsvFileResult<T>( rows.ToAsyncEnumerable(), $"{FileName}-{First:yyyy-MM-dd}-to-{Last:yyyy-MM-dd}.csv", [ "Date", "Staff", .. Columns.Select( c => c.Name ), "Processed" ], Cells );
	}

	/// <param name="confirmed">The person agreed to lose what clearing the row deletes.</param>
	/// <returns>204 once marked; 400 with the problem.</returns>
	public async Task<IActionResult> OnPostProcessedAsync( string? id, bool on, bool confirmed )
	{
		if ( !Valid() || id is null ) return BadRequest();
		if ( await FindAsync( id ) is not { } row ) return NotFound();
		if ( row.ProcessedAt is not null == on ) return new NoContentResult();
		if ( on && NotReadyBecause( row ) is { } why ) return BadRequest( new[] { new LogProblem( null, $"{why}." ) } );

		if ( !on && !confirmed && Loses( row ) is not null ) return BadRequest( new[] { new LogProblem( null, "This lesson changed after the page loaded, so nothing was cleared. Clear it again to see what you'd lose." ) } );

		if ( on ) Processing.Mark( db, row, Me, Now );
		else Processing.Unmark( db, row );
		return await Processing.TrySaveAsync( db ) ? new NoContentResult() : BadRequest( new[] { new LogProblem( null, StaffLog.Changed ) } );
	}

	/// <param name="stamp">The <see cref="ReportModel.Stamp"/> the page showed.</param>
	public async Task<IActionResult> OnPostAllAsync( string? stamp )
	{
		if ( !Valid() || Problem is not null ) return BadRequest();

		var rows = await LoadAsync( track: true );
		var ready = rows.Where( r => r.ProcessedAt is null && NotReadyBecause( r ) is null ).ToList();
		var saved = stamp == Stamp;
		if ( saved )
		{
			ready.ForEach( row => Processing.Mark( db, row, Me, Now ) );
			saved = await Processing.TrySaveAsync( db );
		}

		if ( saved ) TempData[ "Message" ] = $"{Count( ready.Count, "row" )} marked processed.";
		else TempData[ "Error" ] = RowsChanged;
		return LocalRedirect( FilterUrl( Math.Max( 1, PageNumber ) ) );
	}

	public async Task<IActionResult> OnPostDeleteAsync( int id )
	{
		if ( !Valid() ) return BadRequest();
		if ( await FindAsync( $"{id}" ) is not { } row || Processing.IsLesson( row ) ) return NotFound();

		if ( await StaffLog.DeleteAsync( db, row ) ) TempData[ "Message" ] = "Row deleted.";
		else TempData[ "Error" ] = StillProcessed;
		return LocalRedirect( FilterUrl( Math.Max( 1, PageNumber ) ) );
	}

	/// <returns>204 once saved; 400 with every problem.</returns>
	protected async Task<IActionResult> SaveAsync( string? id, Func<T, Task<IReadOnlyList<LogProblem>>> save, Func<T, string>? message = null )
	{
		if ( id is null || await FindAsync( id ) is not { } row ) return NotFound();

		var problems = await save( row );
		if ( problems.Count > 0 ) return BadRequest( problems );

		TempData[ "Message" ] = message?.Invoke( row ) ?? "Row saved.";
		return new NoContentResult();
	}

	private bool Valid() => ModelState.IsValid && Period is ThisWeek or LastWeek or Custom;

	private async Task<IReadOnlyList<T>> LoadAsync( bool track )
	{
		var everyone = Problem is null ? await EntriesAsync( First, Last, track ) : [];
		var known = options.CurrentValue.Staff.Where( s => !s.Shared ).Select( s => new Person( s.Email, s.Name ) ).ToList();
		// A picked person with no rows in this period still shows as picked.
		People = [ .. known.Concat( everyone.Select( e => new Person( e.StaffEmail, e.StaffName ) ) ).Concat( Staff.Select( s => new Person( s, s ) ) )
			.DistinctBy( p => p.Key, StringComparer.OrdinalIgnoreCase ).OrderBy( p => p.Name, StringComparer.OrdinalIgnoreCase ) ];

		var rows = Staff.Length == 0 ? everyone : [ .. everyone.Where( e => Staff.Contains( e.StaffEmail, StringComparer.OrdinalIgnoreCase ) ) ];
		Total = rows.Count;
		TotalMinutes = HasHours ? rows.Sum( Minutes ) ?? 0 : null;
		Processed = rows.Count( r => r.ProcessedAt is not null );
		Ready = rows.Count( r => r.ProcessedAt is null && NotReadyBecause( r ) is null );
		Stamp = Convert.ToHexString( SHA256.HashData( Encoding.UTF8.GetBytes( JsonSerializer.Serialize( rows.Select( r => Cells( r ).Prepend( Key( r ) ) ) ) ) ) );
		return rows;
	}

	private IEnumerable<string?> Cells( T row ) =>
		[ $"{row.Date:yyyy-MM-dd}", row.StaffName, .. Columns.Select( c => c.Cell( row ) ), row.ProcessedAt is null ? "No" : "Yes" ];
}
