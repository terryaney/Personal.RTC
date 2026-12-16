using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Rtc.Import.Report;
using Rtc.Web.Pages.Courts;

namespace Rtc.Import.Tables;

/// <summary>
/// With <c>Import:Data</c> set to Sample, a typical week of bookings for the next 14 days so the booking pages have something to show (RTC-07, 2026-11-28):
/// Indoor from Terry's sheets (RTC-04), Outdoor a summer guess, each date cut to its site's hours; players are the seeded made-up members only.
/// Classes and PCT are weekly series, one per template and weekday; program bookings run to the end of each site's current season, everything else to the last sample date.
/// A template court that another import step already holds is left out.
/// </summary>
public static class SampleBookingImport
{
	private const int Days = 14;
	private const string CreatedBy = "import";

	/// <param name="Name">The program's name for a Class / Program booking, the group's for a PCT booking (null is No Group); ignored otherwise.</param>
	private sealed record Template( TimeOnly Start, TimeOnly End, BookingType Type, string? Name, int[] Courts, ClassLink? Class = null, string? CourtDisplay = null );
	private sealed record ClassLink( SiteProgram Program, ProgramSchedule Schedule, ProgramLevel Level, HoursRow? Special );

	/// <summary>Who teaches the sample private lessons, in tenths of them (Terry, 2026-12-15).</summary>
	private static readonly (string Pro, int Tenths)[] lessonPros =
	[
		( "Korni Staniszewska", 6 ),
		( "Dang Lee", 1 ),
		( "John Kauss", 1 ),
		( "Erich Grabowski", 1 ),
		( "Ani Bulbulian", 1 )
	];

	private static readonly Template[] IndoorWeekday =
	[
		T( "8:00", "9:30", BookingType.Pct, "Morning Regulars", 4, 5 ),
		T( "9:00", "11:00", BookingType.Program, "Senior Doubles", 1, 2, 3 ),
		T( "9:30", "11:00", BookingType.Reservation, null, 6 ),
		T( "11:00", "12:30", BookingType.Reservation, null, 4 ),
		T( "12:00", "14:00", BookingType.PrivateLesson, null, 6 ),
		T( "13:00", "14:00", BookingType.PrivateLesson, null, 1 ),
		T( "15:00", "18:00", BookingType.PrivateLesson, null, 6 ),
		T( "18:00", "19:30", BookingType.Reservation, null, 5 ),
		T( "18:00", "20:00", BookingType.PrivateLesson, null, 6 ),
		T( "19:00", "20:30", BookingType.Pct, "Hanson Group", 1, 2 ),
		T( "19:30", "21:00", BookingType.Pct, "Tuesday Night Doubles", 3, 4 ),
		T( "20:00", "21:00", BookingType.Program, "Boot Camp", 5, 6 )
	];

	private static readonly Template[] IndoorSaturday =
	[
		T( "8:00", "12:00", BookingType.PrivateLesson, null, 5 ),
		T( "9:00", "13:00", BookingType.PrivateLesson, null, 6 ),
		T( "11:00", "12:30", BookingType.Reservation, null, 1 ),
		T( "12:00", "13:30", BookingType.Reservation, null, 2 ),
		T( "12:30", "14:00", BookingType.Reservation, null, 3 ),
		T( "15:30", "17:00", BookingType.Reservation, null, 5 ),
		T( "16:00", "18:00", BookingType.PrivateLesson, null, 6 ),
		T( "17:00", "18:30", BookingType.Reservation, null, 1, 2 ),
		T( "18:30", "20:00", BookingType.Pct, null, 3, 4 )
	];

	private static readonly Template[] IndoorSunday =
	[
		T( "8:00", "9:30", BookingType.Reservation, null, 1, 2 ),
		T( "8:00", "11:00", BookingType.PrivateLesson, null, 6 ),
		T( "9:00", "10:30", BookingType.Program, "Boot Camp", 3, 4 ),
		T( "10:00", "11:30", BookingType.Reservation, null, 1 ),
		T( "11:00", "12:30", BookingType.Reservation, null, 5 ),
		T( "12:00", "14:30", BookingType.Program, "USTA League", 1, 2, 3, 4 ),
		T( "14:30", "16:00", BookingType.Program, BigCatsGroupSeed.Name, 3, 4 ),
		T( "15:30", "17:00", BookingType.Reservation, null, 5 ),
		T( "16:00", "17:30", BookingType.Reservation, null, 6 ),
		T( "17:00", "18:30", BookingType.Pct, "Hanson Group", 1, 2, 3 ),
		T( "18:30", "20:00", BookingType.Reservation, null, 2 )
	];

	private static readonly Template[] OutdoorDay =
	[
		T( "8:00", "9:30", BookingType.Reservation, null, 7 ),
		T( "10:00", "11:30", BookingType.Reservation, null, 8, 9 ),
		T( "13:00", "15:00", BookingType.PrivateLesson, null, 14 ),
		T( "17:00", "18:30", BookingType.Reservation, null, 10 ),
		T( "18:00", "20:30", BookingType.Program, "USTA League", 1, 2, 3, 4, 5, 6 )
	];

	public static async Task ImportAsync( IReadOnlyList<SeededMember> members, IReadOnlyDictionary<string, PctGroup> groups, RtcDbContext db, ImportReport report, CancellationToken cancellationToken )
	{
		var table = report.Table( "Booking (sample)", sourceRows: null, "Site", "Date", "Start", "End", "Type", "Shown As", "Courts", "Players" );

		var now = ClubTime.Now( TimeProvider.System );
		var today = DateOnly.FromDateTime( now );
		var last = today.AddDays( Days - 1 );
		var first = today.AddDays( -30 );

		var sites = await db.Sites.ToListAsync( cancellationToken );
		var seasonEnds = ( await db.SiteSeasons.Where( s => s.FirstDate <= today && s.LastDate >= today ).ToListAsync( cancellationToken ) )
			.GroupBy( s => s.SiteId ).ToDictionary( g => g.Key, g => g.Max( s => s.LastDate ) );
		var programLast = seasonEnds.Values.Append( last ).Max();
		var hours = await SiteHours.LoadAsync( db, first, programLast );

		var courts = await db.Courts.Where( c => c.Active ).ToListAsync( cancellationToken );
		var held = ( await db.BookingSlots.Where( s => s.Date >= first && s.Date <= programLast ).Select( s => new { s.CourtId, s.Date, s.Slot } ).ToListAsync( cancellationToken ) )
			.Select( s => ( s.CourtId, s.Date, s.Slot ) ).ToHashSet();
		var rates = await db.CourtRates.Where( r => !r.IsDeleted ).OrderBy( r => r.Sort ).ToListAsync( cancellationToken );
		var activePros = await db.Pros.Where( p => p.Active ).Select( p => p.Name ).ToListAsync( cancellationToken );
		var instructors = lessonPros.Where( p => activePros.Contains( p.Pro ) ).SelectMany( p => Enumerable.Repeat( p.Pro, p.Tenths ) ).ToList();
		var programs = await db.SitePrograms.Where( p => !p.IsDeleted ).ToListAsync( cancellationToken );

		var random = new Random( 2026 );
		var lessons = await LessonPrices.LoadAsync( db );
		var weights = members.Sum( m => m.Bookings + 1 );
		var series = new Dictionary<(int Site, DayOfWeek Day, BookingType Type, string? Name, TimeOnly Start, TimeOnly End, string? Schedule, string? Level, string? Special), BookingSeries>();

		bool Held( int courtId, DateOnly date, Template t )
		{
			var begin = ( t.Start.Hour * 60 + t.Start.Minute ) / BookingSegment.SlotMinutes;
			var finish = ( t.End.Hour * 60 + t.End.Minute ) / BookingSegment.SlotMinutes;

			return Enumerable.Range( begin, finish - begin ).Any( slot => held.Contains( ( courtId, date, slot ) ) );
		}

		foreach ( var site in sites.OrderBy( s => s.Id ) )
		{
			var siteCourts = courts.Where( c => c.SiteId == site.Id ).ToDictionary( c => c.Number );
			var sitePrograms = programs.Where( p => p.SiteId == site.Id ).ToList();
			var classes = sitePrograms.Where( p => p.Slug is "junior-development" or "advanced-player-development" or "quickstart" or "cardio-tennis" ).ToList();
			var siteLast = seasonEnds.TryGetValue( site.Id, out var seasonEnd ) && seasonEnd > last ? seasonEnd : last;
			for ( var date = first; date <= siteLast; date = date.AddDays( 1 ) )
			{
				var day = hours.For( site.Id, date );
				var playing = new List<(Member Member, TimeOnly Start, TimeOnly End)>();

				foreach ( var template in ClassTemplates( site.Code, classes, date, siteCourts.Keys ).Concat( Templates( site.Code, date ) ) )
				{
					if ( date > last && template.Type != BookingType.Program ) continue;
					if ( Cut( template, day.Ranges ) is not { } cut ) continue;
					if ( cut.Class is not null && ( cut.Start != template.Start || cut.End != template.End ) ) continue;

					var available = cut.Courts.Where( number => siteCourts.TryGetValue( number, out var court ) && !Held( court.Id, date, cut ) );
					var free = ( cut.Class is null ? available : available.Take( 1 ) ).ToArray();
					if ( free.Length == 0 ) continue;
					cut = cut with { Courts = free };

					var link = cut.Class;
					var program = link?.Program ?? ( cut.Type == BookingType.Program ? sitePrograms.FirstOrDefault( p => string.Equals( p.Name, cut.Name, StringComparison.OrdinalIgnoreCase ) ) : null );

					var booking = new Booking
					{
						SiteProgram = program,
						Site = site,
						Date = date,
						Start = cut.Start,
						End = cut.End,
						Type = cut.Type,
						PctGroup = cut.Type == BookingType.Pct && cut.Name is not null ? groups[ cut.Name ] : null,
						ProgramName = cut.Type == BookingType.Program ? cut.Name : null,
						ProgramScheduleKey = link?.Schedule.Key,
						ProgramSchedule = link?.Schedule.Name,
						ProgramLevelKey = link?.Level.Key,
						ProgramLevel = link?.Level.Name,
						ProgramSpecialKey = link?.Special?.Key,
						ProgramSpecial = link?.Special?.Label,
						Instructor = cut.Type == BookingType.PrivateLesson && instructors.Count > 0 ? instructors[ random.Next( instructors.Count ) ] : null,
						CourtDisplay = cut.CourtDisplay,
						CreatedBy = CreatedBy,
						CreatedAt = now
					};

					if ( cut.Type is BookingType.Pct or BookingType.Program )
					{
						var key = ( site.Id, date.DayOfWeek, template.Type, template.Name, template.Start, template.End, booking.ProgramScheduleKey, booking.ProgramLevelKey, booking.ProgramSpecialKey );

						if ( !series.TryGetValue( key, out var rule ) )
						{
							series[ key ] = rule = new BookingSeries
							{
								Site = site,
								Weekdays = BookingDialog.DayFlag( date ),
								Start = cut.Start,
								End = cut.End,
								FirstDate = date,
								Type = cut.Type,
								PctGroup = booking.PctGroup,
								SiteProgram = program,
								ProgramName = booking.ProgramName,
								ProgramScheduleKey = booking.ProgramScheduleKey,
								ProgramSchedule = booking.ProgramSchedule,
								ProgramLevelKey = booking.ProgramLevelKey,
								ProgramLevel = booking.ProgramLevel,
								ProgramSpecialKey = booking.ProgramSpecialKey,
								ProgramSpecial = booking.ProgramSpecial,
								CourtDisplay = booking.CourtDisplay,
								CreatedBy = CreatedBy,
								CreatedAt = now
							};
							db.BookingSeries.Add( rule );
						}

						rule.LastDate = date;
						booking.Series = rule;
					}

					foreach ( var number in cut.Courts )
					{
						var segment = new BookingSegment { Booking = booking, Court = siteCourts[ number ], Start = cut.Start, End = cut.End };
						segment.FillSlots( date );
						booking.Segments.Add( segment );
						foreach ( var slot in segment.Slots ) held.Add( ( segment.Court.Id, date, slot.Slot ) );
					}

					var count = cut.Type switch
					{
						BookingType.Reservation => cut.Courts.Length * ( random.NextDouble() < 0.6 ? 2 : 4 ),
						BookingType.PrivateLesson => random.NextDouble() < 0.8 ? 1 : 2,
						_ => 0
					};

					var started = date < today || date == today && cut.Start <= TimeOnly.FromDateTime( now );

					foreach ( var member in PickPlayers( members, weights, count, playing, cut, random ) )
					{
						var rate = DefaultRate( rates.Where( r => r.SiteId == site.Id ), member, date, cut.Start );
						var isMember = member.Memberships.Any( m => m.SiteId == site.Id );
						var lesson = cut.Type == BookingType.PrivateLesson;
						booking.Players.Add( new BookingPlayer
						{
							Member = member,
							Name = $"{member.FirstName} {member.LastName}",
							IsMember = isMember,
							GuestFeeCents = isMember || lesson ? 0 : site.GuestFeeCents ?? 0,
							GuestFeeWaived = !isMember && !lesson && random.NextDouble() < 0.2,
							CourtRate = lesson ? null : rate,
							RateCents = lesson ? lessons.Amount( isMember, (int)( cut.End - cut.Start ).TotalMinutes ) ?? throw new InvalidOperationException( "Missing private lesson price." ) : rate.HourlyCents ?? 0,
							PaidBy = started && random.NextDouble() < 0.8 ? ( random.NextDouble() < 0.5 ? PaymentMethod.Cash : PaymentMethod.Credit ) : null,
							Sort = booking.Players.Count + 1
						} );
						playing.Add( ( member, cut.Start, cut.End ) );
					}

					db.Bookings.Add( booking );
					table.Row(
						site.Name, date.ToString( "ddd MMM d", CultureInfo.InvariantCulture ), SiteHours.Clock( cut.Start ), SiteHours.Clock( cut.End ), cut.Type,
						cut.Type == BookingType.Pct ? PctGroup.PublicLabel( booking.PctGroup ) : BookingSave.ProgramTitle( booking.ProgramName, booking.ProgramLevel ) ?? booking.Instructor, string.Join( ", ", cut.Courts ),
						string.Join( ", ", booking.Players.Select( p => $"{p.Name} ({p.CourtRate?.Name ?? "Private Lesson"}{( p.PaidBy is { } paid ? $", {paid}" : "" )})" ) )
					);
				}
			}
		}
	}

	private static IEnumerable<Template> ClassTemplates( string site, IEnumerable<SiteProgram> programs, DateOnly date, IEnumerable<int> courts )
	{
		foreach ( var program in programs.OrderBy( p => p.Slug == "quickstart" ? 0 : 1 ).ThenBy( p => p.Sort ) )
		{
			int[] preferred = ( program.Slug, site, date.DayOfWeek ) switch
			{
				( "quickstart", "outdoor", _ ) => [ 5, 6 ],
				( "quickstart", _, DayOfWeek.Saturday ) => [ 1, 2 ],
				( "quickstart", _, _ ) => [ 4 ],
				( "advanced-player-development", _, _ ) => [ 3, 4 ],
				( "cardio-tennis", _, _ ) => [ 2 ],
				_ => [ 1, 2, 3, 4 ]
			};
			var courtOrder = preferred.Concat( courts.Order() ).Distinct().ToArray();
			foreach ( var schedule in program.Schedules.Where( s => s.Sessions.Count == 0 || s.Sessions.Any( x =>
				x.Ranges.Any( r => r.First <= date && date <= r.Last ) && !x.Skips.Any( r => r.First <= date && date <= r.Last ) ) ) )
			{
				var times = ( from level in program.Levels
					from row in schedule.Hours
					where row.Days.Contains( date.DayOfWeek )
					from cell in row.Cells
					where cell.LevelKey == level.Key
					from time in cell.Times
					select ( Level: level, Time: time, Special: row.Label is null ? null : row ) ).Distinct().ToList();

				if ( program.Slug == "quickstart" )
				{
					foreach ( var first in times.Where( t => t.Level.Name == "Quickstart I" ) )
					{
						var next = times.FirstOrDefault( t => t.Level.Name == "Quickstart II" && t.Special == first.Special && t.Time.Start == first.Time.End );
						if ( next.Time is not { } second || !FitsSlots( first.Time.Start, second.End ) ) continue;
						var display = $"QS1 {Short( first.Time.Start )}-{Short( first.Time.End )}, QS2 {Short( second.Start )}-{Short( second.End )}";
						if ( first.Special is { } day ) display = $"{day.Label}, {display}";
						yield return new( first.Time.Start, second.End, BookingType.Program, program.Name, courtOrder, new( program, schedule, first.Level, first.Special ), display );
					}
					continue;
				}

				foreach ( var (level, time, special) in times.OrderBy( t => t.Time.Start ).Where( t => FitsSlots( t.Time.Start, t.Time.End ) ) )
					yield return new( time.Start, time.End, BookingType.Program, program.Name, courtOrder, new( program, schedule, level, special ), special?.Label );
			}
		}

		static string Short( TimeOnly time ) => $"{( time.Hour + 11 ) % 12 + 1}:{time.Minute:00}";
		static bool FitsSlots( TimeOnly start, TimeOnly end ) => end > start && start.Ticks % SlotTicks == 0 && end.Ticks % SlotTicks == 0;
	}

	private const long SlotTicks = BookingSegment.SlotMinutes * TimeSpan.TicksPerMinute;

	private static IEnumerable<Template> Templates( string siteCode, DateOnly date ) => siteCode == "outdoor"
		? OutdoorDay
		: date.DayOfWeek switch
		{
			DayOfWeek.Saturday => IndoorSaturday,
			DayOfWeek.Sunday => IndoorSunday,
			_ => IndoorWeekday
		};

	/// <returns>The template inside the first open range it overlaps, trimmed to it; null when the site is closed then.</returns>
	private static Template? Cut( Template template, IReadOnlyList<SiteHours.Range> ranges )
	{
		var range = ranges.FirstOrDefault( r => template.Start < r.Closes && template.End > r.Opens );
		if ( range is null ) return null;

		return template with { Start = template.Start > range.Opens ? template.Start : range.Opens, End = template.End < range.Closes ? template.End : range.Closes };
	}

	/// <returns>Up to <paramref name="count"/> different members, busier ones more often, none already playing at an overlapping time that day.</returns>
	private static List<Member> PickPlayers( IReadOnlyList<SeededMember> members, int weights, int count, List<(Member Member, TimeOnly Start, TimeOnly End)> playing, Template booking, Random random )
	{
		var picked = new List<Member>();

		for ( var tries = 0; picked.Count < count && tries < 200; tries++ )
		{
			var roll = random.Next( weights );
			var member = members.First( m => ( roll -= m.Bookings + 1 ) < 0 ).Member;

			if ( picked.Contains( member ) ) continue;
			if ( playing.Any( p => p.Member == member && p.Start < booking.End && p.End > booking.Start ) ) continue;

			picked.Add( member );
		}

		return picked;
	}

	/// <returns>No Charge for a No Charge member; else the first Court Time or Prime-Time rate whose window covers the start; else Court Time (RTC-04).</returns>
	private static CourtRate DefaultRate( IEnumerable<CourtRate> siteRates, Member member, DateOnly date, TimeOnly start )
	{
		var rates = siteRates.ToList();
		if ( member.Memberships.Any( m => m.SiteId == rates[ 0 ].SiteId && m.NoCharge ) ) return rates.First( r => r.Kind == CourtRateKind.NoCharge );

		var day = date.DayOfWeek == DayOfWeek.Sunday ? RateDays.Sunday : (RateDays)( 1 << ( (int)date.DayOfWeek - 1 ) );

		return rates.FirstOrDefault( r => r.Kind is CourtRateKind.Standard or CourtRateKind.Prime && r.Windows.Any( w => w.Days.HasFlag( day ) && w.From <= start && start < w.Until ) )
			?? rates.First( r => r.Kind == CourtRateKind.Standard );
	}

	private static Template T( string start, string end, BookingType type, string? name, params int[] courts ) =>
		new( TimeOnly.Parse( start, CultureInfo.InvariantCulture ), TimeOnly.Parse( end, CultureInfo.InvariantCulture ), type, name, courts );
}
