using System.Globalization;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Courts;

/// <summary>What the staff booking dialog loads when it opens: the day's open and booked half hours, the player rates, the ball machines and the busiest members (RTC-04 "Booking dialog (staff)").</summary>
public static class BookingDialog
{
	/// <param name="Days">The <see cref="RateDays"/> flags.</param>
	/// <param name="From">Minutes after midnight.</param>
	public sealed record Window( int Days, int From, int Until );

	/// <param name="Initials">"CT", "PT", "NC": the closed Players picker shows them after each name.</param>
	/// <param name="Kind">"standard", "prime", "nocharge", "custom" or "promotion".</param>
	/// <param name="Available">False for a promotion not offered on the day, which is listed but disabled.</param>
	public sealed record Rate( int Id, string Name, string Initials, string Kind, string Note, bool Available, IReadOnlyList<Window> Windows );

	public sealed record Player( int Id, string Name, string? Email, bool NoCharge, bool DisplayMyName, bool Guest );

	/// <param name="Day">The date's <see cref="RateDays"/> flag, for the rate windows.</param>
	/// <param name="Opens">The first open half hour, minutes after midnight; equals <paramref name="Closes"/> when the site is closed all day.</param>
	/// <param name="Free">One string per court in <paramref name="Courts"/>' order, a character per half hour from <paramref name="Opens"/>: "1" open, "0" booked or closed.</param>
	/// <param name="Machines">Ball machines booked per half hour from <paramref name="Opens"/>.</param>
	/// <param name="Now">Minutes after midnight the grid centres on before a start is chosen: now today, opening on a later day.</param>
	/// <param name="Earliest">The first start the Start picker offers, minutes after midnight: the half hour under way today, unless the sign-in may book earlier ones.</param>
	/// <param name="Programs">The Class or Program picker's groups: Juniors, Adults &amp; Seniors, Club Events; a group with no names is left out.</param>
	/// <param name="Instructors">The active pros' names, for a Private Lesson's Instructor.</param>
	public sealed record View( string Date, string DateLabel, int Day, int Opens, int Closes, int Now, int Earliest, IReadOnlyList<int> Courts, IReadOnlyList<string> Free, int BallMachines, IReadOnlyList<int> Machines, IReadOnlyList<Rate> Rates, IReadOnlyList<Player> Players, IReadOnlyList<ProgramChoices> Programs, IReadOnlyList<string> Instructors );

	public sealed record ProgramChoices( string Label, IReadOnlyList<string> Names );

	/// <returns>The start of the half hour under way, minutes after midnight.</returns>
	public static int CurrentSlot( DateTime now ) => ( now.Hour * 60 + now.Minute ) / CourtDay.SlotMinutes * CourtDay.SlotMinutes;

	/// <param name="anyStart">The sign-in may book a start already past today (Admin for now; RTC-04).</param>
	public static async Task<View> LoadAsync( RtcDbContext db, Site site, DateOnly date, DateTime now, bool anyStart )
	{
		var day = await CourtDay.LoadAsync( db, site, date );
		var opens = day.Hours.IsOpen ? day.Hours.Ranges.Min( r => Minutes( r.Opens ) ) : 0;
		var closes = day.Hours.IsOpen ? day.Hours.Ranges.Max( r => Minutes( r.Closes ) ) : 0;
		var slots = ( closes - opens ) / CourtDay.SlotMinutes;

		var free = day.Courts
			.Select( court => string.Concat( Enumerable.Range( 0, slots ).Select( i => day.IsFree( court, opens + i * CourtDay.SlotMinutes ) ? '1' : '0' ) ) )
			.ToList();

		var machines = await MachinesAsync( db, site.Id, date, null );
		var timeOfDay = Minutes( TimeOnly.FromDateTime( now ) );

		return new View(
			date.ToString( "yyyy-MM-dd", CultureInfo.InvariantCulture ),
			date.ToString( "dddd, MMMM d", CultureInfo.InvariantCulture ),
			(int)DayFlag( date ),
			opens,
			closes,
			date == DateOnly.FromDateTime( now ) ? Math.Clamp( timeOfDay, opens, closes ) : opens,
			date == DateOnly.FromDateTime( now ) && !anyStart ? Math.Clamp( CurrentSlot( now ), opens, closes ) : opens,
			day.Courts,
			free,
			await MachineCountAsync( db, site.Id, date ),
			[ .. Enumerable.Range( 0, slots ).Select( i => machines.Count( m => m.Start <= opens + i * CourtDay.SlotMinutes && opens + i * CourtDay.SlotMinutes < m.End ) ) ],
			await RatesAsync( db, site.Id, date ),
			await BookingMembers.SearchAsync( db, null, DateOnly.FromDateTime( now ) ),
			await ProgramsAsync( db, site.Id ),
			await db.Pros.AsNoTracking().Where( p => p.Active && !p.IsDeleted ).OrderBy( p => p.Sort ).Select( p => p.Name ).ToListAsync()
		);
	}

	/// <returns>The site's programs (Juniors; Adults &amp; Seniors) in admin order, then the site's and the club's events by title.</returns>
	private static async Task<IReadOnlyList<ProgramChoices>> ProgramsAsync( RtcDbContext db, int siteId )
	{
		var programs = await db.SitePrograms.AsNoTracking()
			.Where( p => p.SiteId == siteId && !p.IsDeleted )
			.OrderBy( p => p.Sort )
			.Select( p => new { p.Group, p.Name } )
			.ToListAsync();

		var events = await db.Events.AsNoTracking()
			.Where( e => !e.IsDeleted && ( e.SiteId == null || e.SiteId == siteId ) )
			.OrderBy( e => e.Title )
			.Select( e => e.Title )
			.ToListAsync();

		List<ProgramChoices> groups =
		[
			new( "Juniors", [ .. programs.Where( p => p.Group == ProgramGroup.Junior ).Select( p => p.Name ).Distinct() ] ),
			new( "Adults & Seniors", [ .. programs.Where( p => p.Group != ProgramGroup.Junior ).OrderBy( p => p.Group ).Select( p => p.Name ).Distinct() ] ),
			new( "Club Events", [ .. events.Distinct() ] )
		];

		return [ .. groups.Where( g => g.Names.Count > 0 ) ];
	}

	/// <returns>The site's rates a player can be given, in admin order: every kind but PCT, which is a booking type (RTC-04).</returns>
	public static async Task<IReadOnlyList<Rate>> RatesAsync( RtcDbContext db, int siteId, DateOnly date )
	{
		var rates = await db.CourtRates.AsNoTracking()
			.Where( r => r.SiteId == siteId && !r.IsDeleted && r.Kind != CourtRateKind.Pct )
			.OrderBy( r => r.Sort )
			.ToListAsync();

		return [ .. rates.Select( r => new Rate(
			r.Id,
			r.Name,
			Initials( r.Name ),
			r.Kind.ToString().ToLowerInvariant(),
			Note( r ),
			IsOffered( r, date ),
			[ .. r.Windows.Select( w => new Window( (int)w.Days, Minutes( w.From ), Minutes( w.Until ) ) ) ]
		) ) ];
	}

	/// <returns>A promotion is offered on <paramref name="date"/>: inside its Available dates and, when it has When rows, on one of their days. Other kinds always are.</returns>
	public static bool IsOffered( CourtRate rate, DateOnly date ) =>
		rate.Kind != CourtRateKind.Promotion
		|| ( ( rate.AvailableFrom is null || rate.AvailableFrom <= date )
			&& ( rate.AvailableUntil is null || rate.AvailableUntil >= date )
			&& ( rate.Windows.Count == 0 || rate.Windows.Any( w => w.Days.HasFlag( DayFlag( date ) ) ) ) );

	/// <returns>"Court Time" → "CT", "Prime-Time" → "PT"; a one-word name in capitals stays whole.</returns>
	public static string Initials( string name )
	{
		var words = name.Split( [ ' ', '-' ], StringSplitOptions.RemoveEmptyEntries );

		return words.Length == 1 && words[ 0 ] == words[ 0 ].ToUpperInvariant()
			? words[ 0 ]
			: string.Concat( words.Select( w => char.ToUpperInvariant( w[ 0 ] ) ) );
	}

	/// <returns>The season's ball machines at the site on <paramref name="date"/>; 0 with no season.</returns>
	public static Task<int> MachineCountAsync( RtcDbContext db, int siteId, DateOnly date ) => db.SiteSeasons.AsNoTracking()
		.Where( s => s.SiteId == siteId && s.FirstDate <= date && s.LastDate >= date )
		.OrderByDescending( s => s.FirstDate )
		.Select( s => s.BallMachineCount )
		.FirstOrDefaultAsync();

	/// <param name="Start">Minutes after midnight.</param>
	public sealed record Machine( int Start, int End, IReadOnlyList<int> Courts );

	/// <param name="except">A booking being edited, left out; null for a new one.</param>
	/// <returns>The day's bookings holding a ball machine at the site.</returns>
	public static async Task<IReadOnlyList<Machine>> MachinesAsync( RtcDbContext db, int siteId, DateOnly date, int? except )
	{
		var rows = await db.Bookings.AsNoTracking()
			.Where( b => b.SiteId == siteId && b.Date == date && b.BallMachine && b.CancelledAt == null && !b.MovedInside && b.Id != except )
			.Select( b => new { b.Start, b.End, Courts = b.Segments.Select( s => s.Court.Number ).ToList() } )
			.ToListAsync();

		return [ .. rows.Select( r => new Machine( Minutes( r.Start ), Minutes( r.End ), [ .. r.Courts.Distinct().Order() ] ) ) ];
	}

	public static RateDays DayFlag( DateOnly date ) => date.DayOfWeek == DayOfWeek.Sunday ? RateDays.Sunday : (RateDays)( 1 << ( (int)date.DayOfWeek - 1 ) );

	/// <returns>"$24/hr per court · Mon–Fri 4:00 PM–9:00 PM", "$0", "Type an hourly price".</returns>
	private static string Note( CourtRate rate )
	{
		var price = rate.Kind == CourtRateKind.Custom ? "Type an hourly price"
			: rate.HourlyCents is not { } cents ? null
			: cents == 0 ? "$0"
			: $"{( cents / 100m ).ToString( cents % 100 == 0 ? "$0" : "$0.00", CultureInfo.InvariantCulture )}/hr per court";

		var when = rate.Windows.Count == 0 ? null : string.Join( ", ", rate.Windows.Select( w => w.ToString() ) );

		return string.Join( " · ", new[] { price, when }.Where( s => s is not null ) );
	}

	private static int Minutes( TimeOnly time ) => time.Hour * 60 + time.Minute;
}
