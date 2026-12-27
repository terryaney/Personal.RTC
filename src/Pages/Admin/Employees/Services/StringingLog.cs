using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using static Rtc.Web.Pages.Admin.Employees.StaffLog;

namespace Rtc.Web.Pages.Admin.Employees;

/// <summary>Logging racquets strung: from Strung a Racquet, and from the Employees grid.</summary>
public static partial class StringingLog
{
	public const string Processed = "Accounting has processed this racquet, so it can't change.";

	/// <summary>Marks a picked member's id apart from a typed player name.</summary>
	public const string MemberPrefix = "member:";

	/// <summary>The most characters in a player's name, racquet or string.</summary>
	public const int MaxName = 100;
	public const int MaxNote = 500;

	private const string ChoosePlayer = "Choose the player.";

	/// <param name="Date">Ignored by Strung a Racquet, which logs today.</param>
	/// <param name="Player">"member:12", or a typed name.</param>
	public sealed record RowInput( string? Date, string? Player, string? Racquet, string? String1, string? Tension1, string? String2, string? Tension2, string? Note );

	/// <param name="Strings">"RPM Blast 55.0 / Head Lynx 52.0".</param>
	public sealed record Saved( string Title, string Player, string Racquet, string Strings );

	/// <returns>Every problem, or what was recorded for today.</returns>
	public static async Task<(Saved? Saved, IReadOnlyList<LogProblem> Problems)> RecordAsync( RtcDbContext db, Person person, RowInput input, DateTime now )
	{
		var (entry, problems) = await ApplyAsync( db, person, null, input with { Date = $"{now:yyyy-MM-dd}" }, now );
		return entry is null ? ( null, problems ) : ( new( "Racquet Recorded", entry.PlayerName, entry.Racquet, Strings( entry ) ), [] );
	}

	/// <param name="entry">Null adds one for the person.</param>
	/// <param name="accounting">Accounting is saving, on anyone's row, processed or not.</param>
	/// <returns>Every problem, or none once saved.</returns>
	public static async Task<IReadOnlyList<LogProblem>> SaveRowAsync( RtcDbContext db, Person person, StringingEntry? entry, RowInput input, DateTime now, bool accounting = false ) =>
		( await ApplyAsync( db, person, entry, input, now, accounting ) ).Problems;

	/// <returns>The Pro Shop's Strings, in shop order.</returns>
	public static async Task<IReadOnlyList<string>> ShopStringsAsync( RtcDbContext db )
	{
		var labels = await db.PriceItems.AsNoTracking()
			.Where( i => i.PriceGroup.Name.ToLower() == "strings" )
			.OrderBy( i => i.PriceGroup.SiteId ).ThenBy( i => i.PriceGroup.Sort ).ThenBy( i => i.Sort )
			.Select( i => i.Label )
			.ToListAsync();
		return [ .. labels.Distinct( StringComparer.OrdinalIgnoreCase ) ];
	}

	/// <returns>"55.0".</returns>
	public static string Tension( decimal pounds ) => pounds.ToString( "0.0", CultureInfo.InvariantCulture );

	/// <returns>"RPM Blast 55.0", or both strings of a hybrid.</returns>
	public static string Strings( StringingEntry entry ) => entry.String2 is null
		? $"{entry.String1} {Tension( entry.Tension1 )}"
		: $"{entry.String1} {Tension( entry.Tension1 )} / {entry.String2} {Tension( entry.Tension2 ?? entry.Tension1 )}";

	private static async Task<(StringingEntry? Entry, IReadOnlyList<LogProblem> Problems)> ApplyAsync( RtcDbContext db, Person person, StringingEntry? entry, RowInput input, DateTime now, bool accounting = false )
	{
		if ( !accounting && entry?.ProcessedAt is not null ) return ( null, [ new( null, Processed ) ] );

		var problems = new List<LogProblem>();
		if ( !DateOnly.TryParseExact( input.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date ) || date > DateOnly.FromDateTime( now ) )
		{
			problems.Add( new( "date", "Choose a date that isn't in the future." ) );
		}

		var player = input.Player?.Trim() ?? "";
		int? memberId = null;
		if ( player.StartsWith( MemberPrefix, StringComparison.Ordinal ) && int.TryParse( player.AsSpan( MemberPrefix.Length ), out var id ) )
		{
			memberId = id;
			// An unchanged member keeps the name as logged.
			player = entry?.MemberId == id
				? entry.PlayerName
				: await db.Members.Where( m => m.Id == id && m.MergedIntoMemberId == null ).Select( m => ( m.FirstName + " " + m.LastName ).Trim() ).SingleOrDefaultAsync() ?? "";
		}
		if ( player == "" ) problems.Add( new( "player", ChoosePlayer ) );
		else if ( memberId is null && player.Length > MaxName ) problems.Add( new( "player", $"Keep the player's name to {MaxName} characters." ) );

		var racquet = input.Racquet?.Trim() ?? "";
		if ( racquet == "" ) problems.Add( new( "racquet", "Type the racquet." ) );
		else if ( racquet.Length > MaxName ) problems.Add( new( "racquet", $"Keep the racquet to {MaxName} characters." ) );

		var string1 = input.String1?.Trim() ?? "";
		if ( string1 == "" ) problems.Add( new( "string1", "Choose the string." ) );
		else if ( string1.Length > MaxName ) problems.Add( new( "string1", $"Keep the string to {MaxName} characters." ) );

		var (tension1, tension1Problem) = ReadTension( input.Tension1, optional: false );
		if ( tension1Problem is not null ) problems.Add( new( "tension1", tension1Problem ) );

		var string2 = string.IsNullOrWhiteSpace( input.String2 ) ? null : input.String2.Trim();
		if ( string2?.Length > MaxName ) problems.Add( new( "string2", $"Keep the hybrid string to {MaxName} characters." ) );

		var (tension2, tension2Problem) = ReadTension( input.Tension2, optional: true );
		if ( tension2Problem is not null ) problems.Add( new( "tension2", $"Hybrid: {tension2Problem}" ) );
		if ( string2 is null && !string.IsNullOrWhiteSpace( input.Tension2 ) ) problems.Add( new( "string2", "Choose the hybrid string, or clear its tension." ) );

		var note = string.IsNullOrWhiteSpace( input.Note ) ? null : input.Note.Trim();
		if ( note?.Length > MaxNote ) problems.Add( new( "note", $"Keep the note to {MaxNote} characters." ) );
		if ( problems.Count > 0 ) return ( null, problems );

		if ( entry is null )
		{
			entry = new StringingEntry { StaffEmail = person.Email, StaffName = person.Name, CreatedAt = now };
			db.StringingEntries.Add( entry );
		}
		else Touch( entry, person, now );

		entry.Date = date;
		entry.MemberId = memberId;
		entry.PlayerName = player;
		entry.Racquet = racquet;
		entry.String1 = string1;
		entry.Tension1 = tension1!.Value;
		entry.String2 = string2;
		entry.Tension2 = tension2;
		entry.Note = note;

		return await TrySaveAsync( db ) ? ( entry, [] ) : ( null, [ new( null, accounting ? Changed : Processed ) ] );
	}

	private static (decimal? Pounds, string? Problem) ReadTension( string? text, bool optional )
	{
		var typed = text?.Trim() ?? "";
		if ( typed == "" && optional ) return ( null, null );

		return TensionText().IsMatch( typed ) && decimal.Parse( typed, CultureInfo.InvariantCulture ) is >= 30 and <= 70 and var pounds
			? ( pounds, null )
			: ( null, "Tension is 30.0 to 70.0 pounds, with one decimal at most." );
	}

	[GeneratedRegex( @"^[0-9]{2}(\.[0-9])?$" )]
	private static partial Regex TensionText();
}
