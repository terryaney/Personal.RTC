using System.Globalization;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Courts;

/// <summary>What the staff booking dialog loads when it opens: the day's open and booked half hours, the player rates, the ball machines and the busiest members (RTC-04 "Booking dialog (staff)").</summary>
public static class BookingDialog
{
	public const string RescheduleAssetsKey = "RtcBookingReschedule";
	/// <param name="Member">A signed-in member booking their own reservation: no type, rates, payments or desk notes.</param>
	public sealed record Host( string SiteCode, DateOnly Date, DateOnly Today, bool Reschedule = false, bool Member = false );
	/// <param name="Days">The <see cref="RateDays"/> flags.</param>
	/// <param name="From">Minutes after midnight.</param>
	public sealed record Window( int Days, int From, int Until );

	/// <param name="Initials">"CT", "PT", "NC": the closed Players picker shows them after each name.</param>
	/// <param name="Kind">"standard", "prime", "nocharge", "custom" or "promotion".</param>
	/// <param name="Available">False for a promotion not offered on the day, which is listed but disabled.</param>
	/// <param name="Cents">The hourly price, for a member's "CT: $24/hr" line; 0 when none.</param>
	public sealed record Rate( int Id, string Name, string Initials, string Kind, string Note, bool Available, IReadOnlyList<Window> Windows, int Cents = 0 );

	public sealed record Player( int Id, string Name, string? Email, bool NoCharge, bool Guest );

	/// <param name="Day">The date's <see cref="RateDays"/> flag, for the rate windows.</param>
	/// <param name="Opens">The first open half hour, minutes after midnight; equals <paramref name="Closes"/> when the site is closed all day.</param>
	/// <param name="Free">One string per court in <paramref name="Courts"/>' order, a character per half hour from <paramref name="Opens"/>: "1" open, "0" booked or closed.</param>
	/// <param name="Hours">A character per half hour from <paramref name="Opens"/>: "1" while the site is open, booked or not, for a Closed booking's courts.</param>
	/// <param name="Machines">Ball machines booked per half hour from <paramref name="Opens"/>.</param>
	/// <param name="Now">Minutes after midnight the grid centres on before a start is chosen: now today, opening on a later day.</param>
	/// <param name="Programs">The Class or Program picker's groups: Juniors, Adults &amp; Seniors, Drop In Programs, Club Events; a group with no names is left out.</param>
	/// <param name="Instructors">The active pros' names, for a Private Lesson's Instructor.</param>
	/// <param name="Weekday">"Wednesday", for Repeat's "Every Week on Wednesday".</param>
	/// <param name="RepeatUntil">Until's first value, "yyyy-MM-dd": the season's last date.</param>
	/// <param name="RepeatMax">The latest Until, "yyyy-MM-dd": the season's last date.</param>
	/// <param name="Booking">The booking opened for Edit Booking; null for a new one.</param>
	/// <param name="ReadOnly">A booking the sign-in may only look at (a past day, not Admin), worded as Booking Saved is; the form isn't used.</param>
	/// <param name="Groups">The site's PCT groups by name, for Permanent Court Time's Group.</param>
	/// <param name="Self">A signed-in member booking: themselves, the first player; null for staff.</param>
	/// <param name="Earliest">A member's first allowed start, minutes after midnight (the half hour under way today); null for staff.</param>
	public sealed record View( string Date, string DateLabel, int Day, int Opens, int Closes, int Now, IReadOnlyList<int> Courts, IReadOnlyList<string> Free, string Hours, CourtSchedule.View? Schedule, int BallMachines, IReadOnlyList<int> Machines, IReadOnlyList<Rate> Rates, IReadOnlyList<Player> Players, IReadOnlyList<ProgramChoices> Programs, IReadOnlyList<string> Instructors, IReadOnlyList<GroupChoice> Groups, string Weekday, string RepeatUntil, string RepeatMax, Editing? Booking = null, BookingSave.Saved? ReadOnly = null, bool NamesOnly = false, int MachineFeeCents = 0, Player? Self = null, int? Earliest = null );

	public sealed record ProgramChoices( string Label, IReadOnlyList<ProgramChoice> Items );

	/// <summary>A program alone, one of its levels (by schedule when it has several), one of its special days, or a club event; the names are as they are now.</summary>
	/// <param name="Level">The level's name as listed; null on a special day with one level, which still has <paramref name="LevelKey"/>.</param>
	public sealed record ProgramChoice( string Name, string? Schedule = null, string? Level = null, int? ProgramId = null, string? ScheduleKey = null, string? LevelKey = null, int? EventId = null, int? VisitPrice = null, int? PublicVisitPrice = null, string? Special = null, string? SpecialKey = null, int? MaxDropIns = null );

	/// <param name="Shown">What the public schedule shows for it: its name, or "PCT".</param>
	public sealed record GroupChoice( int Id, string Name, string Shown );

	/// <param name="Id">The <see cref="Member"/>; typed guests are members too.</param>
	/// <param name="Custom">A Custom rate's hourly price in dollars, e.g. "15.50"; empty otherwise.</param>
	/// <param name="Paid">A <see cref="PaymentMethod"/> name or null.</param>
	/// <param name="PayerId">As <see cref="BookingPlayer.PaidByMemberId"/>.</param>
	public sealed record EditPlayer( int Id, string Name, string? Email, bool NoCharge, bool Guest, int RateId, string Custom, bool FeeWaived, string? Paid, int? VisitCents, int? PayerId );

	/// <param name="Start">Minutes after midnight.</param>
	public sealed record EditSegment( int Start, IReadOnlyList<int> Courts );

	/// <param name="Start">Minutes after midnight.</param>
	/// <param name="Type">A <see cref="BookingType"/> name.</param>
	/// <param name="Say">"Reservation, Court 4, 4pm-5pm", for the delete confirm.</param>
	/// <param name="Series">"Every Wednesday, until May 12" for a series date; null otherwise.</param>
	/// <param name="SeriesCount">How many bookings in its series fall on this date or later, this one included, for the delete confirm; 0 when not a series.</param>
	/// <param name="Program">A Class / Program's program, level, schedule or event, with their current names; null for other types.</param>
	/// <param name="Loses">What deleting this past booking loses, for the delete confirm's warning: "Pat Quinlan paid Cash", "Ball machine payment (Cash)", "Drop-in names: …"; null for an upcoming booking, empty when nothing is recorded.</param>
	/// <param name="Ended">The booking is over: its type can't change.</param>
	/// <param name="NeedsConfirm">A member made or changed it and staff haven't confirmed it: Save reads Confirm and Save.</param>
	/// <param name="CancelCounts">For the member who made it: cancelling now adds to their cancel count.</param>
	/// <param name="LosesFollowing">The same for deleting this and all that follow, each line starting with its date; null for an upcoming booking, empty when not a series.</param>
	/// <param name="BringingGuestBy">"Terry Aney" when the member who made it is bringing guests (<see cref="Booking.BringingGuest"/>); null otherwise.</param>
	public sealed record Editing( int Id, int Start, int End, string Type, IReadOnlyList<EditSegment> Segments, IReadOnlyList<EditPlayer> Players, bool BallMachine, int? GroupId, ProgramChoice? Program, string? Instructor, string? Reason, string? Notes, string Say, string Title, string? Series, int SeriesCount, string? CourtDisplay, string? MachinePaidBy, int? MachineFeeCents, IReadOnlyList<string>? Loses = null, IReadOnlyList<string>? LosesFollowing = null, bool Ended = false, bool NeedsConfirm = false, bool CancelCounts = false, string? BringingGuestBy = null );

	/// <returns>The start of the half hour under way, minutes after midnight.</returns>
	public static int CurrentSlot( DateTime now ) => ( now.Hour * 60 + now.Minute ) / CourtDay.SlotMinutes * CourtDay.SlotMinutes;

	/// <summary>How many days before today staff (not Admin) may still book, change, delete and record on.</summary>
	public const int StaffPastDays = 4;

	/// <returns>Staff change a booking on today, a later day or one of the last <see cref="StaffPastDays"/> days; Admin on any day.</returns>
	public static bool CanChange( DateOnly date, DateTime now, bool admin ) => admin || date >= DateOnly.FromDateTime( now ).AddDays( -StaffPastDays );

	/// <returns>Record Who Showed Up: staff from the last <see cref="StaffPastDays"/> days up to the class day, never before it; Admin on any day.</returns>
	public static bool CanRecord( DateOnly date, DateTime now, bool admin ) => admin || date <= DateOnly.FromDateTime( now ) && CanChange( date, now, false );

	/// <summary>The dialog for an existing booking: its day with the booking's own courts and ball machine counted as free, and its values, or a read-only view when the sign-in may not change it.</summary>
	/// <param name="names">Record Who Showed Up: the slim dialog with only the player picker, for a drop-in class the sign-in may record on that day.</param>
	/// <param name="moveTo">The Date box's day: the dialog shows that day's courts and the save moves the booking there in place; null keeps its own day.</param>
	/// <returns>Null when the booking isn't at the site or was deleted.</returns>
	public static async Task<View?> LoadBookingAsync( RtcDbContext db, Site site, int id, DateTime now, bool admin, bool names = false, DateOnly? moveTo = null )
	{
		var booking = await BookingParts.WithParts( db ).Include( b => b.SiteProgram ).AsNoTracking().SingleOrDefaultAsync( b => b.Id == id && b.SiteId == site.Id );
		if ( booking is null ) return null;

		var allowed = names ? CanRecord( booking.Date, now, admin ) && booking.IsDropIn : CanChange( booking.Date, now, admin );
		if ( !allowed ) return await LoadAsync( db, site, booking.Date, now ) with { ReadOnly = BookingSave.Describe( booking, now ) };

		var view = await LoadAsync( db, site, moveTo ?? booking.Date, now, booking.Id, [ .. booking.Players.Select( p => p.CourtRateId ).OfType<int>() ], booking.PctGroupId );

		var today = DateOnly.FromDateTime( now );
		var editing = await EditingOfAsync( db, site, booking );
		if ( !names && booking.Date < today )
		{
			List<Booking> following = booking.SeriesId is { } seriesId
				? await BookingParts.WithParts( db ).AsNoTracking().Where( b => b.SeriesId == seriesId && b.Date >= booking.Date && b.Date < today ).ToListAsync()
				: [];
			editing = editing with { Loses = BookingAudits.Loses( [ booking ], false ), LosesFollowing = BookingAudits.Loses( following, true ) };
		}

		if ( !names && BookingSave.Ended( booking.Date, Minutes( booking.End ), now ) ) editing = editing with { Ended = true };

		return view with { Booking = editing, NamesOnly = names };
	}

	internal static async Task<Editing> EditingOfAsync( RtcDbContext db, Site site, Booking booking )
	{
		var start = Minutes( booking.Start );
		var playerIds = booking.Players.Select( p => p.MemberId ).ToList();
		var noCharge = await db.Memberships.Where( m => m.SiteId == site.Id && playerIds.Contains( m.MemberId ) && m.NoCharge ).Select( m => m.MemberId ).ToListAsync();

		return new Editing(
			booking.Id,
			start,
			Minutes( booking.End ),
			booking.Type.ToString(),
			[ .. BookingSave.StretchesOf( booking.Segments.Select( s => ( s.Court.Number, Minutes( s.Start ), Minutes( s.End ) ) ) )
				.Select( s => new EditSegment( s.Start, [ .. s.Courts ] ) ) ],
			[ .. booking.Players.OrderBy( p => p.Sort ).Select( p => new EditPlayer(
				p.MemberId,
				p.Name,
				p.Member.Email,
				noCharge.Contains( p.MemberId ),
				!p.IsMember,
				p.CourtRateId ?? 0,
				p.CourtRate?.Kind == CourtRateKind.Custom ? ( p.RateCents / 100m ).ToString( p.RateCents % 100 == 0 ? "0" : "0.00", CultureInfo.InvariantCulture ) : "",
				p.GuestFeeWaived,
				p.PaidBy?.ToString(),
				booking.Type == BookingType.Program && p.CourtRateId is null ? p.RateCents : null,
				p.PaidByMemberId
			) ) ],
			booking.BallMachine,
			booking.PctGroupId,
			await ProgramOfAsync( db, site.Id, booking ),
			booking.Instructor,
			booking.Reason,
			booking.Notes,
			BookingSave.Say( booking ),
			BookingSave.Title( booking ),
			booking.Series is { } series ? BookingRepeat.Say( series ) : null,
			booking.SeriesId is { } seriesId ? await db.Bookings.CountAsync( b => b.SeriesId == seriesId && b.Date >= booking.Date ) : 0,
			booking.CourtDisplay, booking.BallMachinePaidBy?.ToString(), booking.BallMachineFeeCents,
			NeedsConfirm: booking.Status == BookingStatus.Member,
			BringingGuestBy: booking.BringingGuest
				? await db.Members.Where( m => m.Id == booking.CreatedByMemberId ).Select( m => m.FirstName + " " + m.LastName ).SingleOrDefaultAsync() ?? "The member"
				: null
		);
	}

	/// <returns>The booking's class as a choice with its current names, so the picker shows it even when its level or program has since been deleted; null for no class.</returns>
	private static async Task<ProgramChoice?> ProgramOfAsync( RtcDbContext db, int siteId, Booking booking )
	{
		if ( booking.Type != BookingType.Program ) return null;

		var names = ( await ProgramNames.LoadAsync( db, siteId ) ).For( ProgramNames.Of( booking ) );

		return names.Name is null ? null
			: new ProgramChoice( names.Name, names.Schedule, names.Level, booking.SiteProgramId, booking.ProgramScheduleKey, booking.ProgramLevelKey, booking.EventId, booking.SiteProgram?.RecordDropInNames == true ? booking.SiteProgram.PriceCents : null, booking.SiteProgram?.PublicPriceCents, names.Special, booking.ProgramSpecialKey, booking.SiteProgram?.MaxDropIns );
	}

	/// <param name="except">A booking being edited, whose courts and ball machine count as free.</param>
	/// <param name="keepRates">That booking's players' rates, listed even if since deleted.</param>
	/// <param name="keepGroup">That booking's PCT group, listed even if since deleted.</param>
	/// <param name="member">A signed-in member booking: the slice shows only what the public sees, and no member list, programs, pros or groups load.</param>
	public static async Task<View> LoadAsync( RtcDbContext db, Site site, DateOnly date, DateTime now, int? except = null, IReadOnlyCollection<int>? keepRates = null, int? keepGroup = null, bool member = false )
	{
		var day = await CourtDay.LoadAsync( db, site, date, except );
		var opens = day.Hours.IsOpen ? day.Hours.Ranges.Min( r => Minutes( r.Opens ) ) : 0;
		var closes = day.Hours.IsOpen ? day.Hours.Ranges.Max( r => Minutes( r.Closes ) ) : 0;
		var slots = ( closes - opens ) / CourtDay.SlotMinutes;

		var free = day.Courts
			.Select( court => string.Concat( Enumerable.Range( 0, slots ).Select( i => day.IsFree( court, opens + i * CourtDay.SlotMinutes ) ? '1' : '0' ) ) )
			.ToList();

		var machines = await MachinesAsync( db, site.Id, date, except );
		var timeOfDay = Minutes( TimeOnly.FromDateTime( now ) );

		var repeatMax = await BookingRepeat.MaxUntilAsync( db, site.Id, date );

		return new View(
			date.ToString( "yyyy-MM-dd", CultureInfo.InvariantCulture ),
			date.ToString( "dddd, MMMM d", CultureInfo.InvariantCulture ),
			(int)DayFlag( date ),
			opens,
			closes,
			date == DateOnly.FromDateTime( now ) ? Math.Clamp( timeOfDay, opens, closes ) : opens,
			day.Courts,
			free,
			string.Concat( Enumerable.Range( 0, slots ).Select( i => day.Hours.Ranges.Any( r => Minutes( r.Opens ) <= opens + i * CourtDay.SlotMinutes && opens + ( i + 1 ) * CourtDay.SlotMinutes <= Minutes( r.Closes ) ) ? '1' : '0' ) ),
			member ? CourtSchedule.For( day, CourtSchedule.Public( day ), null ) : await CourtSchedule.PreviewAsync( db, site, day, except ),
			await MachineCountAsync( db, site.Id, date ),
			[ .. Enumerable.Range( 0, slots ).Select( i => machines.Count( m => m.Start <= opens + i * CourtDay.SlotMinutes && opens + i * CourtDay.SlotMinutes < m.End ) ) ],
			await RatesAsync( db, site.Id, date, keepRates ),
			member ? [] : await BookingMembers.SearchAsync( db, null, DateOnly.FromDateTime( now ), site.Id ),
			member ? [] : await ProgramsAsync( db, site.Id ),
			member ? [] : await db.Pros.AsNoTracking().Where( p => p.Active ).OrderBy( p => p.Sort ).Select( p => p.Name ).ToListAsync(),
			member ? [] : await GroupsAsync( db, site.Id, keepGroup ),
			date.DayOfWeek.ToString(),
			repeatMax.ToString( "yyyy-MM-dd", CultureInfo.InvariantCulture ),
			repeatMax.ToString( "yyyy-MM-dd", CultureInfo.InvariantCulture ), MachineFeeCents: site.BallMachineFeeCents ?? 0 );
	}

	private static async Task<IReadOnlyList<ProgramChoices>> ProgramsAsync( RtcDbContext db, int siteId )
	{
		var programs = await db.SitePrograms.AsNoTracking()
			.Where( p => p.SiteId == siteId && !p.IsDeleted )
			.OrderBy( p => p.Sort )
			.ToListAsync();

		var events = await db.Events.AsNoTracking()
			.Where( e => !e.IsDeleted && ( e.SiteId == null || e.SiteId == siteId ) )
			.OrderBy( e => e.Title )
			.Select( e => new ProgramChoice( e.Title, null, null, null, null, null, e.Id ) )
			.ToListAsync();

		var classes = programs.Where( p => !p.RecordDropInNames ).ToList();
		var dropIns = programs.Where( p => p.RecordDropInNames ).OrderBy( p => p.Group ).ToList();

		List<ProgramChoices> groups =
		[
			new( "Juniors", [ .. classes.Where( p => p.Group == ProgramGroup.Junior ).SelectMany( Choices ).Distinct() ] ),
			new( "Adults & Seniors", [ .. classes.Where( p => p.Group != ProgramGroup.Junior ).OrderBy( p => p.Group ).SelectMany( Choices ).Distinct() ] ),
			new( "Drop In Programs", [ .. dropIns.SelectMany( Choices ).Distinct() ] ),
			new( "Club Events", events )
		];

		return [ .. groups.Where( g => g.Items.Count > 0 ) ];

		static IEnumerable<ProgramChoice> Choices( SiteProgram program )
		{
			var choice = new ProgramChoice( program.Name, ProgramId: program.Id, VisitPrice: program.RecordDropInNames ? program.PriceCents : null, PublicVisitPrice: program.PublicPriceCents, MaxDropIns: program.MaxDropIns );
			var severalLevels = program.Levels.Count > 1;
			var severalSchedules = program.Schedules.Count > 1;
			if ( !severalLevels ) yield return choice;

			var schedules = program.Schedules.Count == 0 ? [ null ] : program.Schedules.Select( s => (ProgramSchedule?)s ).ToList();

			foreach ( var schedule in schedules )
			{
				var named = choice with { Schedule = severalSchedules ? schedule?.Name : null, ScheduleKey = schedule?.Key };
				var rows = schedule?.Hours ?? [];

				if ( severalLevels )
				{
					var timed = rows.Any( r => r.Cells.Any( c => c.Times.Count > 0 ) );
					var keys = rows.Where( r => r.Label is null ).SelectMany( r => r.Cells ).Where( c => c.Times.Count > 0 ).Select( c => c.LevelKey ).ToHashSet();

					foreach ( var level in program.Levels.Where( l => !timed || keys.Contains( l.Key ) ) ) yield return named with { Level = level.Name, LevelKey = level.Key };
				}
				else if ( severalSchedules ) yield return named;

				foreach ( var row in rows.Where( r => r is { Label: not null, Key: not null } ) )
				{
					var levels = program.Levels.Where( l => row.Cells.Any( c => c.LevelKey == l.Key && c.Times.Count > 0 ) ).ToList();

					foreach ( var level in levels ) yield return named with
					{
						Special = row.Label,
						SpecialKey = row.Key,
						Level = levels.Count > 1 ? level.Name : null,
						LevelKey = severalLevels ? level.Key : null
					};
				}
			}
		}
	}

	private static async Task<IReadOnlyList<GroupChoice>> GroupsAsync( RtcDbContext db, int siteId, int? keep )
	{
		var groups = await db.PctGroups.AsNoTracking()
			.Where( g => g.SiteId == siteId && ( !g.IsDeleted || g.Id == keep ) )
			.OrderBy( g => g.Name )
			.ToListAsync();

		return [ .. groups.Select( g => new GroupChoice( g.Id, g.Name, PctGroup.PublicLabel( g ) ) ) ];
	}

	/// <returns>The site's rates a player can be given, in admin order: every kind but PCT, which is a booking type (RTC-04).</returns>
	/// <param name="keep">Rates a booking being edited already uses, listed even if since deleted.</param>
	public static async Task<IReadOnlyList<Rate>> RatesAsync( RtcDbContext db, int siteId, DateOnly date, IReadOnlyCollection<int>? keep = null )
	{
		var kept = keep ?? [];
		var rates = await db.CourtRates.AsNoTracking()
			.Where( r => r.SiteId == siteId && ( !r.IsDeleted || kept.Contains( r.Id ) ) && r.Kind != CourtRateKind.Pct )
			.OrderBy( r => r.Sort )
			.ToListAsync();

		return [ .. rates.Select( r => new Rate(
			r.Id,
			r.Name,
			Initials( r.Name ),
			r.Kind.ToString().ToLowerInvariant(),
			Note( r ),
			IsOffered( r, date ),
			[ .. r.Windows.Select( w => new Window( (int)w.Days, Minutes( w.From ), Minutes( w.Until ) ) ) ],
			r.HourlyCents ?? 0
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
			.Where( b => b.SiteId == siteId && b.Date == date && b.BallMachine && !b.MovedInside && b.Id != except )
			.Select( b => new { b.Start, b.End, Courts = b.Segments.Select( s => s.Court.Number ).ToList() } )
			.ToListAsync();

		return [ .. rows.Select( r => new Machine( Minutes( r.Start ), Minutes( r.End ), [ .. r.Courts.Distinct().Order() ] ) ) ];
	}

	public static RateDays DayFlag( DateOnly date ) => date.DayOfWeek == DayOfWeek.Sunday ? RateDays.Sunday : (RateDays)( 1 << ( (int)date.DayOfWeek - 1 ) );

	/// <returns>"$24/hr per court · Mon-Fri 4:00 PM-9:00 PM", "$0", "Type an hourly price".</returns>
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
