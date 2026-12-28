using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Rtc.Import.Report;
using Rtc.Web.Pages.Admin.Accounting;
using Rtc.Web.Pages.Admin.Employees;
using Rtc.Web.Pages.Courts;
using Rtc.Web.Pages.Programs;

namespace Rtc.Import.Tables;

/// <summary>With <c>Import:Data</c> set to Sample, staff hours for the reports: two birthday parties in the two weeks before today, then what the staff in the production settings logged (RTC-22). Class bookings come only from the program snapshot; hours for a week before its first ones come from the programs' schedules, with no booking.</summary>
public static class StaffHoursSeed
{
	/// <summary>Marks the made-up bookings, which Create Snapshot leaves out.</summary>
	public const string CreatedBy = "sample";

	private const int PartyMinutes = 120;
	private const int WeeksBack = 8;
	private const string CoveredNote = "Covered the first half hour";

	/// <param name="BookingId">Null for a class known only from its program's schedule, which <paramref name="Name"/>, <paramref name="Level"/> and <paramref name="Courts"/> then describe.</param>
	private sealed record Taught( DateOnly Date, TimeOnly Start, TimeOnly End, bool Party, int? BookingId, string? Name = null, string? Level = null, string? Courts = null );

	public static async Task AddPartiesAsync( IReadOnlyList<SeededMember> members, RtcDbContext db, ImportReport report, CancellationToken cancellationToken )
	{
		var now = ClubTime.Now( TimeProvider.System );
		var today = DateOnly.FromDateTime( now );
		var first = First( today );
		var table = report.Table( "Booking (sample birthday parties)", null, "Site", "Date", "Type", "Players" );

		var sites = await db.Sites.OrderBy( s => s.Id ).ToListAsync( cancellationToken );
		var hours = await SiteHours.LoadAsync( db, first, today );
		var courts = await db.Courts.Where( c => c.Active ).OrderBy( c => c.Number ).ToListAsync( cancellationToken );
		var held = ( await db.BookingSlots.Where( s => s.Date >= first && s.Date <= today ).Select( s => new { s.CourtId, s.Date, s.Slot } ).ToListAsync( cancellationToken ) )
			.Select( s => ( s.CourtId, s.Date, s.Slot ) ).ToHashSet();

		bool Hold( Booking booking, int siteId, TimeOnly start, TimeOnly end )
		{
			var slots = Enumerable.Range( Slot( start ), Slot( end ) - Slot( start ) ).ToList();
			var court = courts.Where( c => c.SiteId == siteId ).FirstOrDefault( c => !slots.Any( s => held.Contains( ( c.Id, booking.Date, s ) ) ) );
			if ( court is null ) return false;

			slots.ForEach( s => held.Add( ( court.Id, booking.Date, s ) ) );
			var segment = new BookingSegment { Booking = booking, Court = court, Start = start, End = end };
			segment.FillSlots( booking.Date );
			booking.Segments.Add( segment );
			return true;
		}

		var indoor = sites.Single( s => s.Code == "indoor" );
		var custom = await db.CourtRates.FirstAsync( r => r.SiteId == indoor.Id && r.Kind == CourtRateKind.Custom && !r.IsDeleted, cancellationToken );
		var pros = await db.Pros.Where( p => p.Active ).OrderBy( p => p.Sort ).Select( p => p.Name ).Take( 2 ).ToListAsync( cancellationToken );
		var hosts = members.Where( m => !m.Guest ).Take( 3 ).Select( m => m.Member ).ToList();
		foreach ( var (date, party) in new[] { first.AddDays( 5 ), first.AddDays( 13 ) }.Select( ( d, i ) => ( d, i ) ) )
		{
			var open = hours.For( indoor.Id, date ).Ranges;
			for ( var start = new TimeOnly( 13, 0 ); start <= new TimeOnly( 20, 0 ); start = start.AddMinutes( BookingSegment.SlotMinutes ) )
			{
				var end = start.AddMinutes( PartyMinutes );
				if ( !open.Any( r => r.Opens <= start && end <= r.Closes ) ) continue;

				var booking = new Booking { Site = indoor, Date = date, Start = start, End = end, Type = BookingType.BirthdayParty, Instructor = pros.ElementAtOrDefault( party ), CreatedBy = CreatedBy, CreatedAt = now };
				if ( !Hold( booking, indoor.Id, start, end ) ) continue;

				foreach ( var host in party == 0 ? hosts.Take( 2 ) : hosts.Skip( 2 ) )
				{
					booking.Players.Add( new BookingPlayer { Member = host, Name = $"{host.FirstName} {host.LastName}", IsMember = true, CourtRate = custom, RateCents = 5000, PaidBy = PaymentMethod.Credit, Sort = booking.Players.Count + 1 } );
				}
				db.Bookings.Add( booking );
				table.Row( indoor.Name, date.ToString( "ddd MMM d", CultureInfo.InvariantCulture ), "Birthday Party", string.Join( ", ", booking.Players.Select( p => p.Name ) ) );
				break;
			}
		}

		await db.SaveChangesAsync( cancellationToken );
	}

	/// <summary>Logs through the same code as the site, so a sample row is one staff could have saved.</summary>
	public static async Task LogAsync( string staffPath, IReadOnlyList<SeededMember> members, RtcDbContext db, ImportReport report, CancellationToken cancellationToken )
	{
		var table = report.Table( "Staff hours (sample)", null, "Name", "Teaching", "Desk Shifts", "Racquets" );
		var listed = ( await StaffMemberImport.ReadAsync( staffPath, cancellationToken ) ?? [] ).Where( s => s.Email is not null && !s.Shared ).ToList();
		var staff = listed.Select( s => new StaffLog.Person( s.Email!, s.Name ) ).ToList();
		if ( staff.Count == 0 )
		{
			table.Row( "(none)", "No staff in the production settings" );
			return;
		}

		var now = ClubTime.Now( TimeProvider.System );
		var today = DateOnly.FromDateTime( now );
		var first = First( today );
		var days = Enumerable.Range( 0, today.DayNumber - first.DayNumber ).Select( first.AddDays ).ToList();

		await TeachAsync( staff, days, db, now, cancellationToken );
		await WorkDeskAsync( staff, days, db, now );
		await StringAsync( staff, days, members, db, now );

		var accountant = staff[ Math.Max( 0, listed.FindIndex( s => s.DoesAccounting ) ) ];
		var processedTo = first.AddDays( 3 );
		foreach ( var row in ( await db.TeachingEntries.Where( e => e.Date <= processedTo ).ToListAsync( cancellationToken ) ).Cast<StaffLogEntry>()
			.Concat( await db.DeskShifts.Where( e => e.Date <= processedTo ).ToListAsync( cancellationToken ) )
			.Concat( await db.StringingEntries.Where( e => e.Date <= processedTo ).ToListAsync( cancellationToken ) ) )
		{
			Processing.Mark( db, row, accountant, now );
		}
		await db.SaveChangesAsync( cancellationToken );

		foreach ( var person in staff )
		{
			table.Row( person.Name, await db.TeachingEntries.CountAsync( e => e.StaffEmail == person.Email, cancellationToken ),
				await db.DeskShifts.CountAsync( e => e.StaffEmail == person.Email, cancellationToken ), await db.StringingEntries.CountAsync( e => e.StaffEmail == person.Email, cancellationToken ) );
		}
	}

	// Every tenth class stays unlogged, and every sixth has a second pro for its first half hour.
	private static async Task TeachAsync( List<StaffLog.Person> staff, List<DateOnly> days, RtcDbContext db, DateTime now, CancellationToken cancellationToken )
	{
		var (first, last) = ( days[ 0 ], days[ ^1 ] );
		var bookings = await db.Bookings.AsNoTracking().Where( b => ( b.Type == BookingType.Program || b.Type == BookingType.BirthdayParty ) && !b.MovedInside && b.Date >= first && b.Date <= last )
			.OrderBy( b => b.Date ).ThenBy( b => b.Start ).ThenBy( b => b.Id ).ToListAsync( cancellationToken );
		var picks = staff.ToDictionary( p => p, _ => new List<TeachingLog.Pick>() );
		var taught = bookings.Select( b => new Taught( b.Date, b.Start, b.End, b.Type == BookingType.BirthdayParty, b.Id ) )
			.Concat( await LastClassWeekAsync( db, first.AddDays( 14 ), cancellationToken ) )
			.OrderBy( c => c.Date ).ThenBy( c => c.Start ).ToList();
		var busy = new List<(StaffLog.Person Person, Taught Class)>();
		var covered = new List<int>();

		foreach ( var (item, i) in taught.Select( ( c, i ) => ( c, i ) ) )
		{
			if ( i % 10 == 9 && !item.Party ) continue;

			var free = Enumerable.Range( i, staff.Count ).Select( n => staff[ n % staff.Count ] )
				.Where( p => !busy.Any( b => b.Person == p && b.Class.Date == item.Date && b.Class.Start < item.End && item.Start < b.Class.End ) );
			foreach ( var (person, second) in free.Take( i % 6 == 0 || item.Party ? 2 : 1 ).Select( ( p, n ) => ( p, n == 1 ) ).ToList() )
			{
				var part = second && !item.Party;
				busy.Add( ( person, item ) );
				if ( item.BookingId is { } id )
				{
					picks[ person ].Add( new( id, true, part ? "30" : null ) );
					if ( part ) covered.Add( id );
					continue;
				}

				var length = (int)( item.End - item.Start ).TotalMinutes;
				db.TeachingEntries.Add( new()
				{
					Kind = TeachingKind.Class, StaffEmail = person.Email, StaffName = person.Name, ClassName = item.Name!, LevelName = item.Level, Courts = item.Courts,
					Date = item.Date, Start = item.Start, Minutes = part ? 30 : length, ClassMinutes = length, Note = part ? CoveredNote : null, CreatedAt = now
				} );
			}
		}
		foreach ( var (person, chosen) in picks.Where( p => p.Value.Count > 0 ) )
		{
			Require( ( await TeachingLog.RecordAsync( db, person, new( chosen ), now ) ).Problems );
		}
		foreach ( var entry in await db.TeachingEntries.Where( t => t.Minutes < t.ClassMinutes && t.BookingId != null && covered.Contains( t.BookingId.Value ) ).ToListAsync( cancellationToken ) )
		{
			entry.Note = CoveredNote;
		}
		await db.SaveChangesAsync( cancellationToken );

		string[] other = [ "Ball machine lesson for two members", "School gym demo" ];
		foreach ( var (note, i) in other.Select( ( n, i ) => ( n, i ) ) )
		{
			Require( await TeachingLog.SaveRowAsync( db, staff[ i % staff.Count ], null, new( Text( days[ ( i + 1 ) * 4 ] ), "12:15pm", "45", note ), now ) );
		}
	}

	/// <returns>The scheduled classes of the last week before <paramref name="monday"/> that wasn't a break (one with at least half the busiest week's classes); empty when that week has class bookings to log instead.</returns>
	private static async Task<List<Taught>> LastClassWeekAsync( RtcDbContext db, DateOnly monday, CancellationToken cancellationToken )
	{
		var from = monday.AddDays( -7 * WeeksBack );
		var hours = await SiteHours.LoadAsync( db, from, monday.AddDays( -1 ) );
		var programs = await db.SitePrograms.AsNoTracking().Where( p => p.Active && !p.IsDeleted ).OrderBy( p => p.Id ).ToListAsync( cancellationToken );
		var bookings = await db.Bookings.AsNoTracking().Include( b => b.Site ).Include( b => b.Segments ).ThenInclude( s => s.Court )
			.Where( b => b.Type == BookingType.Program && b.Date >= from ).OrderBy( b => b.Date ).ToListAsync( cancellationToken );

		List<Taught> On( DateOnly date ) => [ .. programs.SelectMany( program => program.Schedules
			.Where( s => ClassTimes.RunsOn( s, hours.For( program.SiteId, date ) ) )
			.SelectMany( s => HoursRow.Held( s.Hours, s.Sessions.FirstOrDefault( x => x.Ranges.Any( r => r.First <= date && r.Last >= date ) ) ) )
			.Where( row => row.Days.Contains( date.DayOfWeek ) )
			.SelectMany( row => row.Cells.SelectMany( cell => cell.Times.Select( time =>
			{
				var level = program.Levels.Count == 1 ? null : program.Levels.FirstOrDefault( l => l.Key == cell.LevelKey )?.Name;
				var booked = bookings.FirstOrDefault( b => b.SiteProgramId == program.Id && b.Date.DayOfWeek == date.DayOfWeek && b.Start == time.Start && ( b.ProgramLevelKey ?? cell.LevelKey ) == cell.LevelKey );
				return new Taught( date, time.Start, time.End, false, null, program.Name, BookingSave.ProgramTitle( program.Name, level ) == program.Name ? null : level, booked is null ? null : TeachingLog.Courts( booked ) );
			} ) ) ) ) ];

		var weeks = Enumerable.Range( 1, WeeksBack ).Select( n => monday.AddDays( -7 * n ) )
			.Select( start => ( Start: start, Classes: Enumerable.Range( 0, 7 ).SelectMany( d => On( start.AddDays( d ) ) ).ToList() ) ).ToList();
		var busiest = weeks.Max( w => w.Classes.Count );
		if ( busiest == 0 ) return [];

		var last = weeks.First( w => w.Classes.Count * 2 >= busiest );
		return bookings.Any( b => b.Date >= last.Start && b.Date < last.Start.AddDays( 7 ) ) ? [] : last.Classes;
	}

	private static async Task WorkDeskAsync( List<StaffLog.Person> staff, List<DateOnly> days, RtcDbContext db, DateTime now )
	{
		(string In, string Out)[] shifts = [ ( "8:00am", "12:30pm" ), ( "12:30pm", "5:15pm" ), ( "5:15pm", "10:00pm" ) ];
		foreach ( var (date, i) in days.Select( ( d, i ) => ( d, i ) ) )
		{
			foreach ( var (shift, n) in shifts.Select( ( s, n ) => ( s, n ) ) )
			{
				// Every third day the opener comes back to close; the last person listed closes the last day and never clocks out.
				var leftOpen = n == 2 && date == days[ ^1 ];
				var person = leftOpen ? staff[ ^1 ] : staff[ ( i * 2 + ( n == 2 && i % 3 == 0 ? 0 : n ) ) % staff.Count ];
				if ( leftOpen ) db.DeskShifts.Add( new() { StaffEmail = person.Email, StaffName = person.Name, Date = date, TimeIn = new( 17, 15 ), CreatedAt = now } );
				else Require( await DeskLog.SaveRowAsync( db, person, null, new( Text( date ), shift.In, shift.Out ), now ) );
			}
		}
		await db.SaveChangesAsync();
	}

	private static async Task StringAsync( List<StaffLog.Person> staff, List<DateOnly> days, IReadOnlyList<SeededMember> members, RtcDbContext db, DateTime now )
	{
		var strings = await StringingLog.ShopStringsAsync( db );
		string[] racquets = [ "Babolat Pure Drive", "Wilson Blade 98", "Head Speed MP", "Yonex EZONE 100", "Prince Phantom" ];
		string[] tensions = [ "55", "52.5", "48", "57", "50.5" ];
		string?[] notes = [ null, "Small crack at 2 o'clock", null, null, "Wants it by Saturday", null ];
		var guests = members.Where( m => m.Guest ).Concat( members.Where( m => !m.Guest ) ).Select( m => m.Member.Id ).ToList();
		if ( strings.Count == 0 ) strings = [ "Synthetic Gut 16" ];

		for ( var i = 0; i < days.Count * 3 / 2; i++ )
		{
			// Every fifth player and every seventh string is typed; every fourth racquet is a hybrid, half of them at one tension.
			var player = i % 5 == 4 ? "Walk-in Player" : $"{StringingLog.MemberPrefix}{guests[ i * 7 % guests.Count ]}";
			var hybrid = i % 4 == 1 ? "Customer's own gut" : null;
			Require( await StringingLog.SaveRowAsync( db, staff[ i % staff.Count ], null, new( Text( days[ i * 2 / 3 ] ), player, racquets[ i % racquets.Length ],
				i % 7 == 6 ? "Luxilon Alu Power 125" : strings[ i % strings.Count ], tensions[ i % tensions.Length ], hybrid, hybrid is not null && i % 8 == 1 ? "53" : null, notes[ i % notes.Length ] ), now ) );
		}
	}

	private static void Require( IReadOnlyList<LogProblem> problems )
	{
		if ( problems.Count > 0 ) throw new InvalidOperationException( $"Sample staff hours didn't save: {string.Join( " ", problems.Select( p => p.Message ) )}" );
	}

	private static DateOnly First( DateOnly today ) => ClubTime.Monday( today ).AddDays( -14 );
	private static int Slot( TimeOnly time ) => ( time.Hour * 60 + time.Minute ) / BookingSegment.SlotMinutes;
	private static string Text( DateOnly date ) => date.ToString( "yyyy-MM-dd", CultureInfo.InvariantCulture );
}
