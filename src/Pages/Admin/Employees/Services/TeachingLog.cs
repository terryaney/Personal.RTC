using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Courts;
using Rtc.Web.Pages.Shared;
using static Rtc.Web.Pages.Admin.Employees.StaffLog;

namespace Rtc.Web.Pages.Admin.Employees;

/// <summary>Logging classes and birthday parties taught: from Classes Taught, and from the Employees grid with Other Teaching.</summary>
public static class TeachingLog
{
	public const string Processed = "Accounting has processed this class, so it can't change.";
	public const string OtherName = "Other";
	public const int MaxNote = 500;
	private const string Reload = "Close this and open it again to see the current classes.";

	/// <summary>One class or party in the Classes Taught list.</summary>
	/// <param name="ShortTitle">The program by its Short Name, for phones: "APD - Big Dog".</param>
	/// <param name="Detail">The Court Display line and special day, or "for" a party's hosts; null for none.</param>
	/// <param name="Full">Its length in minutes.</param>
	/// <param name="Logged">The minutes this person logged; null when they haven't.</param>
	/// <param name="Note">The logged row's note.</param>
	public sealed record Item( int Id, bool Party, string Title, string ShortTitle, string? Detail, string Courts, string Time, int Full, int? Logged, bool Processed, string? Note );

	/// <param name="Minutes">As typed; blank for the full class.</param>
	/// <param name="On">Ticked; false removes the logged row.</param>
	public sealed record Pick( int Id, bool On, string? Minutes );

	public sealed record PicksInput( IReadOnlyList<Pick>? Picks );

	/// <param name="Text">"Recorded 2 classes, 1.83 hours; removed 1."</param>
	/// <param name="Lines">Each class recorded or changed.</param>
	public sealed record Saved( string Title, string Text, IReadOnlyList<string> Lines );

	/// <summary>A class's row takes only Minutes and Note; an Other row takes all four.</summary>
	public sealed record RowInput( string? Date, string? Start, string? Minutes, string? Note );

	private sealed record Taught( string Name, string? Level, string ShortTitle, string? Detail, string? Players, string Courts );

	/// <param name="instructor">The person's name as a pro: parties booked with them come first.</param>
	/// <returns>The day's classes and parties that have started, at every site, classes first.</returns>
	public static async Task<IReadOnlyList<Item>> ClassesAsync( RtcDbContext db, Person person, DateOnly date, string? instructor, DateTime now )
	{
		var bookings = await Started( db, now ).Where( b => b.Date == date ).AsNoTracking().ToListAsync();
		var ids = bookings.Select( b => (int?)b.Id ).ToList();
		var logged = await db.TeachingEntries.AsNoTracking().Where( t => t.StaffEmail == person.Email && ids.Contains( t.BookingId ) ).ToDictionaryAsync( t => t.BookingId!.Value );
		var taught = await TaughtAsync( db, bookings );

		return [ .. bookings
			.OrderBy( b => b.Type == BookingType.BirthdayParty )
			.ThenBy( b => b.Type == BookingType.BirthdayParty && b.Instructor != instructor )
			.ThenBy( b => b.Start ).ThenBy( b => taught[ b.Id ].Name ).ThenBy( b => b.Id )
			.Select( b =>
			{
				var (entry, what) = ( logged.GetValueOrDefault( b.Id ), taught[ b.Id ] );
				return new Item( b.Id, b.Type == BookingType.BirthdayParty, Title( what.Name, what.Level ), what.ShortTitle, what.Detail, what.Courts,
					$"{SiteHours.Clock( b.Start )}-{SiteHours.Clock( b.End )}", entry?.ClassMinutes ?? Length( b ), entry?.Minutes, entry?.ProcessedAt is not null, entry?.Note );
			} ) ];
	}

	/// <returns>Every problem, or what was saved; nothing saves unless everything does.</returns>
	public static async Task<(Saved? Saved, IReadOnlyList<LogProblem> Problems)> RecordAsync( RtcDbContext db, Person person, PicksInput input, DateTime now )
	{
		var picks = ( input.Picks ?? [] ).DistinctBy( p => p.Id ).ToDictionary( p => p.Id );
		if ( picks.Count == 0 ) return ( null, [ new( null, "Check the classes you taught." ) ] );

		var ids = picks.Keys.ToList();
		var bookings = await Started( db, now ).Where( b => ids.Contains( b.Id ) ).AsNoTracking().ToDictionaryAsync( b => b.Id );
		var entries = await db.TeachingEntries.Where( t => t.StaffEmail == person.Email && t.BookingId != null && ids.Contains( t.BookingId.Value ) ).ToDictionaryAsync( t => t.BookingId!.Value );
		var taught = await TaughtAsync( db, bookings.Values );

		var problems = new List<LogProblem>();
		var (added, changed, removed) = ( new List<TeachingEntry>(), new List<TeachingEntry>(), new List<TeachingEntry>() );
		foreach ( var pick in picks.Values )
		{
			var entry = entries.GetValueOrDefault( pick.Id );
			if ( entry is null && !pick.On ) continue;
			if ( entry?.ProcessedAt is not null )
			{
				problems.Add( new( null, $"{Say( entry )}: {Processed}" ) );
				continue;
			}
			if ( !pick.On )
			{
				removed.Add( entry! );
				continue;
			}
			if ( entry is null )
			{
				if ( !bookings.TryGetValue( pick.Id, out var booking ) )
				{
					problems.Add( new( null, $"A class you checked was cancelled or moved. {Reload}" ) );
					continue;
				}
				entry = From( booking, taught[ pick.Id ], person, now );
				added.Add( entry );
			}
			else changed.Add( entry );

			var (minutes, problem) = TypedMinutes.Read( pick.Minutes, entry.ClassMinutes );
			if ( problem is not null ) problems.Add( new( $"minutes-{pick.Id}", $"{Say( entry )}: {problem}" ) );
			else entry.Minutes = minutes!.Value;
		}
		if ( problems.Count > 0 ) return ( null, problems );

		changed.ForEach( entry => Touch( entry, person, now ) );
		db.TeachingEntries.AddRange( added );
		db.TeachingEntries.RemoveRange( removed );
		try
		{
			if ( !await TrySaveAsync( db ) ) return ( null, [ new( null, $"Accounting processed one of these classes while this was open. {Reload}" ) ] );
		}
		catch ( DbUpdateException )
		{
			// A second click or tab recorded one first; the one-row-per-booking index refused this one.
			db.ChangeTracker.Clear();
			if ( !await db.TeachingEntries.AnyAsync( t => t.StaffEmail == person.Email && t.BookingId != null && ids.Contains( t.BookingId.Value ) ) ) throw;
			return ( null, [ new( null, $"One of these classes is already recorded. {Reload}" ) ] );
		}

		string?[] parts =
		[
			added.Count == 0 ? null : $"recorded {Count( added.Count )}, {Hours( added.Sum( t => t.Minutes ) )} hours",
			changed.Count == 0 ? null : $"changed the minutes on {Count( changed.Count )}",
			removed.Count == 0 ? null : $"removed {Count( removed.Count )}"
		];
		var text = string.Join( "; ", parts.Where( p => p is not null ) );
		if ( text == "" ) text = "nothing changed";

		return ( new( "Classes Recorded", $"{char.ToUpperInvariant( text[ 0 ] )}{text[ 1.. ]}.",
			[ .. added.Concat( changed ).OrderBy( t => t.Date ).ThenBy( t => t.Start ).Select( t => t.Minutes < t.ClassMinutes ? $"{Say( t )}, {t.Minutes} of {t.ClassMinutes} minutes" : Say( t ) ) ] ), [] );
	}

	/// <param name="entry">Null adds an Other row for the person.</param>
	/// <param name="accounting">Accounting is saving, on anyone's row, processed or not.</param>
	/// <returns>Every problem, or none once saved.</returns>
	public static async Task<IReadOnlyList<LogProblem>> SaveRowAsync( RtcDbContext db, Person person, TeachingEntry? entry, RowInput input, DateTime now, bool accounting = false )
	{
		if ( !accounting && entry?.ProcessedAt is not null ) return [ new( null, Processed ) ];

		var problems = new List<LogProblem>();
		var other = entry is null || entry.Kind == TeachingKind.Other;
		var note = string.IsNullOrWhiteSpace( input.Note ) ? null : input.Note.Trim();
		var date = entry?.Date ?? default;
		var start = entry?.Start;
		if ( other )
		{
			var today = DateOnly.FromDateTime( now );
			var hasDate = DateOnly.TryParseExact( input.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date ) && date <= today;
			if ( !hasDate ) problems.Add( new( "date", "Choose a date that isn't in the future." ) );

			( start, var problem ) = TypedTime.Read( input.Start );
			if ( problem is not null ) problems.Add( new( "start", $"Time: {problem}" ) );
			else if ( hasDate && date == today && start > TimeOnly.FromDateTime( now ) ) problems.Add( new( "start", "Teaching can't start later than now." ) );
		}

		var (minutes, minutesProblem) = TypedMinutes.Read( input.Minutes, other ? null : entry!.ClassMinutes );
		if ( minutesProblem is not null ) problems.Add( new( "minutes", minutesProblem ) );
		if ( other && note is null ) problems.Add( new( "note", "Say what you taught in the note, so accounting knows." ) );
		if ( note?.Length > MaxNote ) problems.Add( new( "note", $"Keep the note to {MaxNote} characters." ) );
		if ( problems.Count > 0 ) return problems;

		if ( entry is null )
		{
			entry = new TeachingEntry { Kind = TeachingKind.Other, ClassName = OtherName, StaffEmail = person.Email, StaffName = person.Name, CreatedAt = now };
			db.TeachingEntries.Add( entry );
		}
		else Touch( entry, person, now );

		entry.Date = date;
		entry.Start = start!.Value;
		entry.Minutes = minutes!.Value;
		entry.Note = note;

		return await TrySaveAsync( db ) ? [] : [ new( null, accounting ? Changed : Processed ) ];
	}

	/// <returns>"Junior Development - Advanced".</returns>
	public static string Title( TeachingEntry entry ) => Title( entry.ClassName, entry.LevelName );

	/// <returns>"1.83".</returns>
	public static string Hours( int minutes ) => ( minutes / 60d ).ToString( "0.00", CultureInfo.InvariantCulture );

	/// <returns>What follows the date on a card: ", 4:15pm, 90m (1.5h)", or ", 4:15pm, 20m of 45m (0.3h)".</returns>
	public static string Card( TeachingEntry entry ) =>
		$", {SiteHours.Clock( entry.Start )}, {entry.Minutes}m{( entry.Minutes < entry.ClassMinutes ? $" of {entry.ClassMinutes}m" : "" )} ({( entry.Minutes / 60d ).ToString( "0.#", CultureInfo.InvariantCulture )}h)";

	/// <returns>"Courts 5, 6", or "Outdoor Court 2".</returns>
	internal static string Courts( Booking booking ) =>
		booking.Site.Code == AdminSite.Indoor ? BookingParts.Courts( booking ) : $"{PublicLayout.ShortName( booking.Site )} {BookingParts.Courts( booking )}";

	/// <returns>"Morgan Reed, Taylor Brandt"; null for none.</returns>
	internal static string? Players( Booking booking )
	{
		var names = string.Join( ", ", booking.Players.OrderBy( p => p.Sort ).Select( p => $"{p.Member.FirstName} {p.Member.LastName}".Trim() ) );
		return names == "" ? null : names;
	}

	// A class moved inside for rain is listed by its indoor booking alone.
	private static IQueryable<Booking> Started( RtcDbContext db, DateTime now )
	{
		var (today, time) = ( DateOnly.FromDateTime( now ), TimeOnly.FromDateTime( now ) );
		return db.Bookings
			.Include( b => b.Site )
			.Include( b => b.Segments ).ThenInclude( s => s.Court )
			.Include( b => b.Players ).ThenInclude( p => p.Member )
			.AsSplitQuery()
			.Where( b => ( b.Type == BookingType.Program || b.Type == BookingType.BirthdayParty ) && !b.MovedInside && ( b.Date < today || b.Date == today && b.Start <= time ) );
	}

	private static async Task<Dictionary<int, Taught>> TaughtAsync( RtcDbContext db, IReadOnlyCollection<Booking> bookings )
	{
		var sites = new Dictionary<int, ProgramNames>();
		foreach ( var siteId in bookings.Where( b => b.Type == BookingType.Program ).Select( b => b.SiteId ).Distinct() ) sites[ siteId ] = await ProgramNames.LoadAsync( db, siteId );

		return bookings.ToDictionary( b => b.Id, b =>
		{
			var courts = Courts( b );
			if ( b.Type == BookingType.BirthdayParty )
			{
				var hosts = Players( b );
				return new Taught( "Birthday Party", null, "Birthday Party", hosts is null ? null : $"for {hosts}", hosts, courts );
			}

			var names = sites[ b.SiteId ].For( ProgramNames.Of( b ) );
			var name = names.Name ?? "Class";
			var level = BookingSave.ProgramTitle( name, names.Level ) == name ? null : names.Level;
			return new Taught( name, level, Title( names.CompactName ?? name, level ), CourtSchedule.Join( [ .. new[] { b.CourtDisplay, names.Special }.Distinct( StringComparer.OrdinalIgnoreCase ) ] ), null, courts );
		} );
	}

	private static TeachingEntry From( Booking booking, Taught taught, Person person, DateTime now ) => new()
	{
		Kind = booking.Type == BookingType.BirthdayParty ? TeachingKind.Party : TeachingKind.Class,
		BookingId = booking.Id,
		StaffEmail = person.Email,
		StaffName = person.Name,
		ClassName = taught.Name,
		LevelName = taught.Level,
		Players = taught.Players,
		Courts = taught.Courts,
		Date = booking.Date,
		Start = booking.Start,
		ClassMinutes = Length( booking ),
		CreatedAt = now
	};

	private static string Say( TeachingEntry entry ) => $"{Title( entry )}, {entry.Date.ToString( "ddd, MMM d", CultureInfo.InvariantCulture )} {SiteHours.Clock( entry.Start )}";
	private static string Title( string name, string? level ) => level is null ? name : $"{name} - {level}";
	private static string Count( int classes ) => classes == 1 ? "1 class" : $"{classes} classes";
	internal static int Length( Booking booking ) => (int)( booking.End - booking.Start ).TotalMinutes;
}
