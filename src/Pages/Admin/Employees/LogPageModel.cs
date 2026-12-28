using System.Linq.Expressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Admin.Employees;

/// <summary>The filter and paging every staff log page shares: a person's own logs and accounting's reports.</summary>
public abstract class LogPageModel( TimeProvider time, string defaultPeriod ) : PageModel
{
	public const string AllDates = "all";
	public const string ThisWeek = "this";
	public const string LastWeek = "last";
	public const string Custom = "custom";

	// Nullable, or a missing period would fail the implicit Required check.
	[BindProperty( SupportsGet = true )]
	public string? Period { get; set; } = defaultPeriod;

	[BindProperty( SupportsGet = true )]
	public DateOnly? From { get; set; }

	[BindProperty( SupportsGet = true )]
	public DateOnly? To { get; set; }

	[BindProperty( SupportsGet = true, Name = "processed" )]
	public bool IncludeProcessed { get; set; }

	/// <summary>When Show was clicked: without Include Processed, only rows processed before it are left out. Null on the click itself.</summary>
	[BindProperty( SupportsGet = true )]
	public DateTime? Shown { get; set; }

	[BindProperty( SupportsGet = true, Name = "p" )]
	public int PageNumber { get; set; } = 1;

	public string DefaultPeriod { get; } = defaultPeriod;
	public abstract string FilterPage { get; }
	protected abstract int RowsPerPage { get; }

	public DateTime Now { get; } = ClubTime.Now( time );
	public DateOnly Today => DateOnly.FromDateTime( Now );
	public int Total { get; protected set; }

	/// <summary>Rows the filter leaves out only because they are processed.</summary>
	public int Hidden { get; protected set; }

	/// <summary>Minutes for the whole filter; null for a log without hours.</summary>
	public int? TotalMinutes { get; protected set; }
	public int Processed { get; protected set; }

	/// <summary>Unprocessed rows that can't be processed yet: shifts still open.</summary>
	public int NotReady { get; protected set; }
	public int Ready => Total - Processed - NotReady;

	/// <summary>Some rows listed were processed after Show, so showing the same filter again would drop them.</summary>
	public bool Outdated { get; protected set; }

	public IReadOnlyList<(string Value, string Label)> Periods =>
	[
		.. DefaultPeriod == AllDates ? [ ( AllDates, "All Dates" ) ] : Array.Empty<(string, string)>(),
		( ThisWeek, "This Week" ), ( LastWeek, "Last Week" ), ( Custom, "Custom Dates" )
	];

	public DateOnly First => Period switch { AllDates => DateOnly.MinValue, ThisWeek => ClubTime.Monday( Today ), Custom => From ?? LastMonday, _ => LastMonday };
	public DateOnly Last => Period switch { AllDates => DateOnly.MaxValue, Custom => To ?? First.AddDays( 6 ), _ => First.AddDays( 6 ) };

	/// <summary>What Custom Dates starts from when another period is showing.</summary>
	public (DateOnly From, DateOnly To) Suggested => Period == AllDates ? ( LastMonday, LastMonday.AddDays( 6 ) ) : ( First, Last );

	/// <summary>Why the filter can't run; null when it can.</summary>
	public string? Problem => Period != Custom ? null
		: From is null || To is null ? "Choose both dates, From and To."
		: To < From ? "The To date must be on or after the From date." : null;

	public string EmptyText => Hidden > 0 ? "Everything here is processed. Turn on Include Processed to see it."
		: Period == AllDates ? "Nothing logged yet." : "Nothing logged for this filter.";

	public int Pages => Math.Max( 1, (int)Math.Ceiling( Total / (double)RowsPerPage ) );
	public ListPaging Paging => new( PageNumber, Pages, PageNumber > 1 ? FilterUrl( PageNumber - 1 ) : null, PageNumber < Pages ? FilterUrl( PageNumber + 1 ) : null );

	public string Dates => Period == AllDates ? "All Dates" : $"{First:ddd, MMM d} - {Last:ddd, MMM d, yyyy}";

	public static string Count( int number, string noun ) => $"{number:N0} {noun}{( number == 1 ? "" : "s" )}";

	private DateOnly LastMonday => ClubTime.Monday( Today ).AddDays( -7 );
	private DateTime ShownAt => Shown ?? Now.AddTicks( -( Now.Ticks % TimeSpan.TicksPerMillisecond ) );

	/// <returns>The page's URL with this filter, keeping the rows this Show listed.</returns>
	public string FilterUrl( int page, string? handler = null, object? key = null )
	{
		var custom = Period == Custom;
		var values = FilterValues();
		values[ "period" ] = Period == DefaultPeriod ? null : Period;
		values[ "from" ] = custom && From is { } from ? $"{from:yyyy-MM-dd}" : null;
		values[ "to" ] = custom && To is { } to ? $"{to:yyyy-MM-dd}" : null;
		values[ "processed" ] = IncludeProcessed ? "true" : null;
		values[ "shown" ] = IncludeProcessed ? null : ShownAt.ToString( "yyyy-MM-ddTHH:mm:ss.fff", System.Globalization.CultureInfo.InvariantCulture );
		values[ "p" ] = page == 1 ? null : page;
		values[ "id" ] = key;
		return Url.Page( FilterPage, handler, values )!;
	}

	/// <returns>What a page filters by besides the dates and Include Processed.</returns>
	protected virtual RouteValueDictionary FilterValues() => [];

	protected bool Valid() => ModelState.IsValid && Periods.Any( p => p.Value == Period );

	/// <returns>Whether Include Processed, or its being off, lists a row.</returns>
	protected Expression<Func<T, bool>> Listed<T>() where T : StaffLogEntry
	{
		if ( IncludeProcessed ) return _ => true;

		var shown = ShownAt;
		return e => e.ProcessedAt == null || e.ProcessedAt >= shown;
	}
}

/// <summary>One of the signed-in person's own logs: filtered and paged.</summary>
public abstract class LogPageModel<T>( TimeProvider time ) : LogPageModel( time, AllDates ) where T : StaffLogEntry
{
	/// <summary>The rows on this page.</summary>
	public IReadOnlyList<T> Rows { get; private set; } = [];

	protected override int RowsPerPage => 25;
	protected StaffLog.Person Person => StaffLog.Person.From( User );

	/// <summary>The person's rows, newest first.</summary>
	protected abstract IOrderedQueryable<T> Mine { get; }

	/// <returns>The rows' minutes, null for a log without hours, and how many are still open.</returns>
	protected virtual Task<(int? Minutes, int Open)> TotalsAsync( IQueryable<T> rows ) => Task.FromResult<(int?, int)>( ( null, 0 ) );

	protected virtual Task LoadPageAsync() => Task.CompletedTask;

	public async Task<IActionResult> OnGetAsync()
	{
		if ( !Valid() || PageNumber < 1 ) return BadRequest();

		if ( Problem is null )
		{
			var (first, last) = ( First, Last );
			var dated = Mine.AsNoTracking().Where( e => e.Date >= first && e.Date <= last );
			var listed = dated.Where( Listed<T>() );
			Total = await listed.CountAsync();
			Hidden = await dated.CountAsync() - Total;
			Processed = await listed.CountAsync( e => e.ProcessedAt != null );
			Outdated = !IncludeProcessed && Processed > 0;
			( TotalMinutes, NotReady ) = await TotalsAsync( listed );
			if ( PageNumber > Pages ) return LocalRedirect( FilterUrl( Pages ) );
			Rows = await listed.Skip( ( PageNumber - 1 ) * RowsPerPage ).Take( RowsPerPage ).ToListAsync();
		}

		await LoadPageAsync();
		return Page();
	}
}
