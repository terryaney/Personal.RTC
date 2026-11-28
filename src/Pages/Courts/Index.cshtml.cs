using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Home;
using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.Courts;

public sealed class CourtsModel( RtcDbContext db, TimeProvider time ) : PageModel
{
	/// <summary>What the page's 2-minute timer redraws: the 60/90-Min lines and Open Times, or why there are none.</summary>
	public sealed record Refresh( IReadOnlyList<Availability.Column> Lines, OpenTimes.View? Open, string? Closed );

	/// <summary>Both sites, Indoor first, with their active court counts, for the site tabs.</summary>
	public IReadOnlyList<(PublicLayout.SiteInfo Site, int Courts)> Tabs { get; private set; } = [];

	public PublicLayout.SiteInfo Site { get; private set; } = null!;

	public int Courts { get; private set; }

	public int BookingWindowDays { get; private set; }

	public DateOnly Date { get; private set; }

	public bool IsToday { get; private set; }

	/// <summary>"?date=2026-12-02" for a day other than today, kept by the site tabs; empty for today.</summary>
	public string DateQuery { get; private set; } = "";

	public WeekStrip.View Week { get; private set; } = null!;

	/// <summary>The 60-Min and 90-Min lines; empty when the site is closed that day.</summary>
	public IReadOnlyList<Availability.Column> Lines { get; private set; } = [];

	/// <summary>Null when the site is closed that day or for the rest of it; <see cref="Closed"/> says which.</summary>
	public OpenTimes.View? Open { get; private set; }

	/// <summary>"Closed for the rest of the day", "Closed for the season · reopens May 16"; null while open.</summary>
	public string? Closed { get; private set; }

	/// <summary>The public's Full Schedule, drawn only for <c>?view=schedule</c> until Terry decides to show it (RTC-04).</summary>
	public CourtSchedule.View? Schedule { get; private set; }

	public async Task<IActionResult> OnGetAsync( string site, string? date, string? view )
	{
		if ( !await LoadAsync( site, date, view == "schedule" ) ) return NotFound();

		return Page();
	}

	public async Task<IActionResult> OnGetRefreshAsync( string site, string? date )
	{
		if ( !await LoadAsync( site, date, false ) ) return NotFound();

		return new JsonResult( new Refresh( Lines, Open, Closed ) );
	}

	/// <returns>False for an unknown site.</returns>
	private async Task<bool> LoadAsync( string site, string? date, bool schedule )
	{
		var now = ClubTime.Now( time );
		var today = DateOnly.FromDateTime( now );
		var sites = await db.Sites.AsNoTracking().OrderBy( s => s.Id ).ToListAsync();

		var row = sites.SingleOrDefault( s => s.Code == site.ToLowerInvariant() );
		if ( row is null ) return false;

		var counts = await db.Courts.AsNoTracking().Where( c => c.Active ).GroupBy( c => c.SiteId ).Select( g => new { g.Key, Count = g.Count() } ).ToDictionaryAsync( g => g.Key, g => g.Count );
		var chosen = DateOnly.TryParseExact( date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed ) ? parsed : today;
		if ( chosen < today || chosen > today.AddDays( row.BookingWindowDays ) ) chosen = today;

		var day = await CourtDay.LoadAsync( db, row, chosen );
		var timeOfDay = TimeOnly.FromDateTime( now );

		Tabs = [ .. sites.Select( s => ( PublicLayout.Info( s ), counts.GetValueOrDefault( s.Id ) ) ) ];
		Site = PublicLayout.Info( row );
		Courts = counts.GetValueOrDefault( row.Id );
		BookingWindowDays = row.BookingWindowDays;
		Date = chosen;
		IsToday = chosen == today;
		DateQuery = IsToday ? "" : $"?date={chosen:yyyy-MM-dd}";
		Week = WeekStrip.For( row.Code, chosen, today, row.BookingWindowDays );
		Lines = Availability.Columns( day, IsToday ? timeOfDay : TimeOnly.MinValue );
		Open = OpenTimes.For( day, IsToday ? timeOfDay : null );

		if ( Open is null ) Closed = await ClosedTextAsync( row, day.Hours, chosen );
		if ( schedule ) Schedule = CourtSchedule.For( day, IsToday ? timeOfDay : null );

		return true;
	}

	private async Task<string> ClosedTextAsync( Site row, SiteHours.Day day, DateOnly date )
	{
		if ( day.IsOpen ) return "Closed for the rest of the day";

		var hours = await SiteHours.LoadAsync( db, date, date.AddDays( HomeHero.LookAheadDays ) );
		var reopens = HomeHero.NextOpen( hours, row.Id, date );
		var closed = day.InSeason ? $"Closed {date:dddd}" : "Closed for the season";

		return reopens is { } next ? $"{closed} · reopens {next:dddd, MMMM d}" : closed;
	}
}
