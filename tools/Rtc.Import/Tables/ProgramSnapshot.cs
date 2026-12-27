using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Rtc.Import.Report;

namespace Rtc.Import.Tables;

/// <summary>
/// Every program and every Class / Program booking and series exactly as Terry scheduled them by hand in rtc.db (<c>InitialImportData/program-snapshot.json</c>),
/// captured with the Import Database task's Create Snapshot and laid over the workbook's programs by the Programs, Members and Sample imports (RTC-07 Import mapping).
/// </summary>
public static class ProgramSnapshot
{
	/// <param name="Program">"indoor/boot-camp": the program's site and slug.</param>
	/// <param name="Series">The booking's series, by its place in <see cref="Snapshot.Series"/>.</param>
	public sealed record Snapshot( string CapturedFrom, DateTime CapturedAt, List<ProgramRow> Programs, List<SeriesRow> Series, List<BookingRow> Bookings );
	public sealed record ProgramRow( string Site, Dictionary<string, JsonElement> Values );
	public sealed record SeriesRow( string Site, string? Program, Dictionary<string, JsonElement> Values );
	public sealed record BookingRow( string Site, string? Program, int? Series, Dictionary<string, JsonElement> Values, List<SegmentRow> Segments );
	public sealed record SegmentRow( int Court, TimeOnly Start, TimeOnly End );

	private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };
	private static readonly JsonSerializerOptions Compact = new( Options ) { WriteIndented = false };

	public static Snapshot Load( string path ) => JsonSerializer.Deserialize<Snapshot>( File.ReadAllText( path ), Options )
		?? throw new InvalidOperationException( $"{path} holds no program snapshot." );

	public static async Task WriteAsync( RtcDbContext db, string from, string path, CancellationToken cancellationToken )
	{
		var snapshot = await CaptureAsync( db, from, cancellationToken );
		Directory.CreateDirectory( Path.GetDirectoryName( path )! );
		await File.WriteAllTextAsync( path, JsonSerializer.Serialize( snapshot, Options ), cancellationToken );
		Console.WriteLine( $"Program snapshot: {snapshot.Programs.Count} programs, {snapshot.Series.Count} series, {snapshot.Bookings.Count} bookings to {path}" );
	}

	/// <returns>The live programs, and every Class / Program series and booking, in a fixed order so two captures of the same data match.</returns>
	public static async Task<Snapshot> CaptureAsync( RtcDbContext db, string from, CancellationToken cancellationToken )
	{
		var sites = await db.Sites.AsNoTracking().ToDictionaryAsync( s => s.Id, s => s.Code, cancellationToken );
		var all = await db.SitePrograms.AsNoTracking().ToListAsync( cancellationToken );
		var names = all.ToDictionary( p => p.Id, p => p.IsDeleted ? null : $"{sites[ p.SiteId ]}/{p.Slug}" );

		var programs = all.Where( p => !p.IsDeleted )
			.Select( p => new ProgramRow( sites[ p.SiteId ], Values( db, p ) ) )
			.OrderBy( r => r.Site, StringComparer.Ordinal ).ThenBy( r => r.Values[ nameof( SiteProgram.Slug ) ].GetString(), StringComparer.Ordinal )
			.ToList();

		string? ProgramOf( int? id ) => id is not { } at ? null
			: names[ at ] ?? throw new InvalidOperationException( $"A Class / Program booking or series points at deleted program {at}; the program snapshot can't carry it." );

		var series = ( await db.BookingSeries.AsNoTracking().Where( s => s.Type == BookingType.Program ).ToListAsync( cancellationToken ) )
			.Select( s => ( s.Id, Row: Refuse( new SeriesRow( sites[ s.SiteId ], ProgramOf( s.SiteProgramId ), Values( db, s ) ), s.PctGroupId, s.EventId ) ) )
			.OrderBy( s => s.Row.Site, StringComparer.Ordinal ).ThenBy( s => s.Row.Program, StringComparer.Ordinal ).ThenBy( s => Text( s.Row ), StringComparer.Ordinal )
			.ToList();
		var seriesAt = series.Select( ( s, i ) => ( s.Id, i ) ).ToDictionary( s => s.Id, s => s.i );

		var bookings = ( await db.Bookings.AsNoTracking().Where( b => b.Type == BookingType.Program && b.CreatedBy != StaffHoursSeed.CreatedBy )
				.Include( b => b.Segments ).ThenInclude( s => s.Court ).Include( b => b.Players ).AsSplitQuery().ToListAsync( cancellationToken ) )
			.Select( b => b.Players.Count > 0 || b.RainFromBookingId is not null || b.CreatedByMemberId is not null || b.SeriesId is { } id && !seriesAt.ContainsKey( id )
				? throw new InvalidOperationException( $"Class / Program booking {b.Id} has drop-ins, a rain move, a member creator or a series that isn't a program's; the program snapshot can't carry it." )
				: Refuse( new BookingRow( sites[ b.SiteId ], ProgramOf( b.SiteProgramId ), b.SeriesId is { } s ? seriesAt[ s ] : null, Values( db, b ),
					[ .. b.Segments.OrderBy( s => s.Start ).ThenBy( s => s.Court.Number ).Select( s => new SegmentRow( s.Court.Number, s.Start, s.End ) ) ] ), b.PctGroupId, b.EventId ) )
			.OrderBy( r => r.Site, StringComparer.Ordinal ).ThenBy( r => r.Values[ nameof( Booking.Date ) ].GetString(), StringComparer.Ordinal )
			.ThenBy( r => r.Values[ nameof( Booking.Start ) ].GetString(), StringComparer.Ordinal ).ThenBy( Text, StringComparer.Ordinal )
			.ToList();

		return new Snapshot( from, DateTime.Now, programs, [ .. series.Select( s => s.Row ) ], bookings );
	}

	/// <summary>Lays each snapshot program over the workbook's program of the same site and slug, or adds it; a workbook program the snapshot doesn't have stays as imported.</summary>
	public static void ApplyPrograms( Snapshot snapshot, RtcDbContext db, ImportReport report )
	{
		var table = report.Table( "SiteProgram (program-snapshot.json)", snapshot.Programs.Count, "Site", "Program", "From The Workbook" );
		var applied = new List<SiteProgram>();

		foreach ( var row in snapshot.Programs )
		{
			var site = db.Sites.Local.Single( s => s.Code == row.Site );
			var slug = row.Values[ nameof( SiteProgram.Slug ) ].GetString();
			var program = db.SitePrograms.Local.SingleOrDefault( p => p.Site == site && p.Slug == slug && !p.IsDeleted );
			var was = program is null ? "Not in the workbook: added"
				: Text( Values( db, program ) ) == Text( row.Values ) ? "Same" : $"Replaced: {string.Join( ", ", Changed( db, program, row.Values ) )}";

			if ( program is null )
			{
				program = new SiteProgram { Site = site, Slug = "", Name = "" };
				db.SitePrograms.Add( program );
			}

			Set( db, program, row.Values );
			applied.Add( program );
			table.Row( site.Name, program.Name, was );
		}

		foreach ( var left in db.SitePrograms.Local.Except( applied ) )
		{
			table.Row( left.Site.Name, left.Name, "Not in the snapshot: kept from the workbook" );
		}
	}

	/// <summary>Adds the snapshot's series and bookings, on the same courts and keys, then checks a capture of the database matches the snapshot.</summary>
	public static async Task ApplyBookingsAsync( Snapshot snapshot, RtcDbContext db, ImportReport report, CancellationToken cancellationToken )
	{
		var sites = await db.Sites.ToDictionaryAsync( s => s.Code, cancellationToken );
		var programs = await db.SitePrograms.Where( p => !p.IsDeleted ).ToListAsync( cancellationToken );
		var courts = await db.Courts.ToListAsync( cancellationToken );

		SiteProgram? ProgramOf( string? name ) => name is null ? null
			: programs.Single( p => $"{sites.Values.Single( s => s.Id == p.SiteId ).Code}/{p.Slug}" == name );

		var series = snapshot.Series.Select( row =>
		{
			var rule = new BookingSeries { CreatedBy = "" };
			Set( db, rule, row.Values );
			rule.Site = sites[ row.Site ];
			rule.SiteProgram = ProgramOf( row.Program );
			db.BookingSeries.Add( rule );
			return rule;
		} ).ToList();

		var table = report.Table( "Booking (program-snapshot.json)", snapshot.Bookings.Count, "Site", "Program", "Bookings", "Series", "First", "Last" );
		foreach ( var row in snapshot.Bookings )
		{
			var booking = new Booking { CreatedBy = "" };
			Set( db, booking, row.Values );
			booking.Site = sites[ row.Site ];
			booking.SiteProgram = ProgramOf( row.Program );
			booking.Series = row.Series is { } at ? series[ at ] : null;

			foreach ( var part in row.Segments )
			{
				var segment = new BookingSegment { Booking = booking, Court = courts.Single( c => c.SiteId == booking.Site.Id && c.Number == part.Court ), Start = part.Start, End = part.End };
				segment.FillSlots( booking.Date );
				booking.Segments.Add( segment );
			}

			db.Bookings.Add( booking );
		}

		await db.SaveChangesAsync( cancellationToken );

		foreach ( var group in snapshot.Bookings.GroupBy( b => b.Program ).OrderBy( g => g.Key, StringComparer.Ordinal ) )
		{
			var dates = group.Select( b => b.Values[ nameof( Booking.Date ) ].GetString()! ).Order( StringComparer.Ordinal ).ToList();
			table.Row( group.First().Site, group.Key ?? "(typed name)", group.Count(), group.Select( b => b.Series ).Distinct().Count( s => s is not null ), dates[ 0 ], dates[ ^1 ] );
		}

		await VerifyAsync( snapshot, db, bookings: true, cancellationToken );
	}

	/// <summary>Throws unless the database's programs (and, with <paramref name="bookings"/>, its program series and bookings) capture exactly as the snapshot.</summary>
	public static async Task VerifyAsync( Snapshot snapshot, RtcDbContext db, bool bookings, CancellationToken cancellationToken )
	{
		var now = await CaptureAsync( db, snapshot.CapturedFrom, cancellationToken );
		var wanted = snapshot.Programs.Select( p => $"{p.Site}/{p.Values[ nameof( SiteProgram.Slug ) ].GetString()}" ).ToHashSet();
		var programs = now.Programs.Where( p => wanted.Contains( $"{p.Site}/{p.Values[ nameof( SiteProgram.Slug ) ].GetString()}" ) ).ToList();

		Same( "programs", snapshot.Programs, programs );
		if ( !bookings ) return;

		Same( "series", snapshot.Series, now.Series );
		Same( "bookings", snapshot.Bookings, now.Bookings );
	}

	private static void Same<T>( string what, List<T> expected, List<T> actual )
	{
		var first = expected.Count != actual.Count ? -1 : expected.Select( Text ).Zip( actual.Select( Text ) ).TakeWhile( p => p.First == p.Second ).Count();
		if ( first == expected.Count ) return;

		throw new InvalidOperationException( first < 0
			? $"The program snapshot didn't round-trip: {expected.Count} {what} in the snapshot, {actual.Count} imported."
			: $"The program snapshot didn't round-trip: {what} row {first} differs.\nSnapshot: {Text( expected[ first ] )}\nImported: {Text( actual[ first ] )}" );
	}

	private static T Refuse<T>( T row, int? pctGroupId, int? eventId ) => pctGroupId is null && eventId is null ? row
		: throw new InvalidOperationException( "A Class / Program booking or series has a PCT group or an event; the program snapshot can't carry it." );

	/// <returns>Every mapped column but the key and the foreign keys, which the snapshot carries by site code, program slug, series place and court number.</returns>
	private static IEnumerable<IProperty> Columns<T>( RtcDbContext db ) =>
		db.Model.FindEntityType( typeof( T ) )!.GetProperties().Where( p => !p.IsPrimaryKey() && !p.IsForeignKey() && p.PropertyInfo is not null );

	private static Dictionary<string, JsonElement> Values<T>( RtcDbContext db, T entity ) =>
		Columns<T>( db ).ToDictionary( p => p.Name, p => JsonSerializer.SerializeToElement( p.PropertyInfo!.GetValue( entity ), p.ClrType, Options ) );

	private static void Set<T>( RtcDbContext db, T entity, Dictionary<string, JsonElement> values )
	{
		foreach ( var column in Columns<T>( db ) )
		{
			column.PropertyInfo!.SetValue( entity, values[ column.Name ].Deserialize( column.ClrType, Options ) );
		}
	}

	private static IEnumerable<string> Changed<T>( RtcDbContext db, T entity, Dictionary<string, JsonElement> values ) =>
		Values( db, entity ).Where( v => Text( v.Value ) != Text( values[ v.Key ] ) ).Select( v => v.Key );

	private static string Text<T>( T value ) => JsonSerializer.Serialize( value, Compact );
}
