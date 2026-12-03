using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Rtc.Web.Infrastructure;

/// <summary>
/// A site's brochure draft for Seasonal Maintenance Mode (RTC-12): a copy of <c>rtc.db</c>, <c>rtc.draft.{site}.db</c>, that the site's
/// brochure pages edit until Apply copies its brochure rows into live or Discard deletes it.
/// </summary>
public sealed partial class BrochureDrafts( IOptions<RtcOptions> options, TimeProvider time, SiteValuesCache values, ILogger<BrochureDrafts> logger )
{
	public const string LiveFileName = "rtc.db";
	private const string DraftPrefix = "rtc.draft.";
	private const string DraftSuffix = ".db";
	private const string NotesSuffix = ".json";

	/// <summary>How far a draft's next ids start above any id live or another draft has handed out.</summary>
	private const int IdGap = 50;

	/// <param name="Owner">SQL for the id of the site that owns row <c>{1}</c> in schema <c>{0}</c> (main or draft).</param>
	private sealed record DraftedTable( string Name, string Label, string Owner, bool SoftDeletes );

	/// <summary>The brochure tables a draft brings back, parents before children; every other table always edits live.</summary>
	private static readonly IReadOnlyList<DraftedTable> Tables =
	[
		new( nameof( Site ), "Site settings", "{1}.Id", false ),
		new( nameof( SiteSeason ), "Seasons", "{1}.SiteId", false ),
		new( nameof( SeasonHours ), "Season hours", "(SELECT s.SiteId FROM {0}.SiteSeason s WHERE s.Id = {1}.SeasonId)", false ),
		new( nameof( MembershipDue ), "Membership dues", "{1}.SiteId", true ),
		new( nameof( CourtRate ), "Court rates", "{1}.SiteId", true ),
		new( nameof( PriceGroup ), "Price groups", "{1}.SiteId", true ),
		new( nameof( PriceItem ), "Price items", "(SELECT g.SiteId FROM {0}.PriceGroup g WHERE g.Id = {1}.PriceGroupId)", true ),
		// A Home list photo has neither owner, so it never matches a site and always edits live.
		new( nameof( Photo ), "Photos", "coalesce( {1}.SiteId, (SELECT g.SiteId FROM {0}.PriceGroup g WHERE g.Id = {1}.PriceGroupId) )", false ),
		new( nameof( SiteProgram ), "Programs", "{1}.SiteId", false )
	];

	/// <summary><see cref="Site"/> columns Apply leaves as live has them.</summary>
	private static readonly string[] SiteColumnsKept = [ nameof( Site.Id ), nameof( Site.Code ), nameof( Site.MaintenanceStartedAt ) ];

	/// <summary>One table's changes in a draft, for the leave dialog.</summary>
	public sealed record TableChanges( string Label, int Added, int Changed, int Removed )
	{
		public string Text => string.Join( ", ", new[] { ( Added, "added" ), ( Changed, "changed" ), ( Removed, "removed" ) }.Where( p => p.Item1 > 0 ).Select( p => $"{p.Item1} {p.Item2}" ) );
	}

	private string DataPath => options.Value.DataPath;

	public static string FileName( string siteCode ) => $"{DraftPrefix}{siteCode}{DraftSuffix}";

	public string PathFor( string siteCode ) => Path.Combine( DataPath, FileName( siteCode ) );

	public bool Exists( string siteCode ) => File.Exists( PathFor( siteCode ) );

	/// <summary>The AI's brochure results last processed and not yet applied; deleted by their Apply, by the draft's Apply or Discard, and by a new mode.</summary>
	public string ProcessedPath( string siteCode ) => Path.Combine( DataPath, $"{DraftPrefix}{siteCode}.processed{NotesSuffix}" );

	/// <summary>What the last AI Brochure Import applied to the draft, for reviewing afterwards; deleted like <see cref="ProcessedPath"/> and by the next Process.</summary>
	public string AppliedPath( string siteCode ) => Path.Combine( DataPath, $"{DraftPrefix}{siteCode}.applied{NotesSuffix}" );

	/// <param name="siteCode">The site whose draft to open; null for live.</param>
	public string ConnectionString( string? siteCode ) => RtcDbContext.ConnectionString( DataPath, siteCode is null ? LiveFileName : FileName( siteCode ) );

	/// <summary>A new context on the site's draft, for a live request that reads it; the caller disposes it.</summary>
	public RtcDbContext OpenDraft( string siteCode ) =>
		new( new DbContextOptionsBuilder<RtcDbContext>().UseSqlite( ConnectionString( siteCode ) ).Options );

	/// <returns>The site whose draft a connection string opens; null for live.</returns>
	public static string? SiteOf( string? connectionString )
	{
		var file = connectionString is null ? null : Path.GetFileName( new SqliteConnectionStringBuilder( connectionString ).DataSource );
		return file is not null && file.StartsWith( DraftPrefix, StringComparison.OrdinalIgnoreCase ) && file.EndsWith( DraftSuffix, StringComparison.OrdinalIgnoreCase )
			? file[ DraftPrefix.Length..^DraftSuffix.Length ]
			: null;
	}

	/// <returns>Live's connection string, from any connection string in the same data folder.</returns>
	public static string LiveConnectionString( string connectionString ) =>
		RtcDbContext.ConnectionString( Path.GetDirectoryName( new SqliteConnectionStringBuilder( connectionString ).DataSource ) ?? "", LiveFileName );

	/// <summary>Deletes every draft in <paramref name="dataPath"/>; the importer calls it with <c>rtc.db</c>.</summary>
	public static void DeleteAll( string dataPath )
	{
		SqliteConnection.ClearAllPools();

		foreach ( var file in Directory.EnumerateFiles( dataPath, $"{DraftPrefix}*{DraftSuffix}" ).Concat( Directory.EnumerateFiles( dataPath, $"{DraftPrefix}*{NotesSuffix}" ) ) )
		{
			File.Delete( file );
		}
	}

	/// <summary>Copies live into a new draft for the site, replacing any left from before.</summary>
	public async Task CreateAsync( string siteCode )
	{
		var path = PathFor( siteCode );
		var temp = $"{path}.tmp";

		Discard( siteCode );
		File.Delete( temp );

		await using ( var live = await OpenAsync( LivePath ) )
		{
			await ExecuteAsync( live, "VACUUM INTO $path", ( "$path", temp ) );
		}

		var sequences = new Dictionary<string, long>();

		foreach ( var source in OtherDraftPaths( siteCode ).Prepend( LivePath ) )
		{
			await using var connection = await OpenAsync( source );

			foreach ( var table in Tables.Select( t => t.Name ).Append( nameof( ContentHistory ) ) )
			{
				var used = await ScalarAsync( connection, $"SELECT max( coalesce( ( SELECT seq FROM sqlite_sequence WHERE name = $name ), 0 ), coalesce( ( SELECT max( Id ) FROM \"{table}\" ), 0 ) )", ( "$name", table ) );
				sequences[ table ] = Math.Max( sequences.GetValueOrDefault( table ), used );
			}
		}

		await using ( var draft = await OpenAsync( temp ) )
		{
			await ExecuteAsync( draft, $"DELETE FROM \"{nameof( MaintenanceCheck )}\"" );

			foreach ( var ( table, used ) in sequences )
			{
				var next = used + IdGap;

				if ( await ExecuteAsync( draft, "UPDATE sqlite_sequence SET seq = $seq WHERE name = $name", ( "$seq", next ), ( "$name", table ) ) == 0 )
				{
					await ExecuteAsync( draft, "INSERT INTO sqlite_sequence ( name, seq ) VALUES ( $name, $seq )", ( "$seq", next ), ( "$name", table ) );
				}
			}
		}

		File.Move( temp, path );
		LogDraftCreated( siteCode );
	}

	/// <summary>Deletes the site's draft and its AI import files, if any; live is unchanged.</summary>
	public void Discard( string siteCode )
	{
		File.Delete( ProcessedPath( siteCode ) );
		File.Delete( AppliedPath( siteCode ) );

		var path = PathFor( siteCode );
		if ( !File.Exists( path ) ) return;

		SqliteConnection.ClearPool( new SqliteConnection( ConnectionString( siteCode ) ) );
		File.Delete( path );
		LogDraftDeleted( siteCode );
	}

	/// <returns>What the draft changes, per table, leaving out tables with no change.</returns>
	public async Task<IReadOnlyList<TableChanges>> ChangesAsync( string siteCode )
	{
		await using var live = await OpenWithDraftAsync( siteCode );
		var siteId = await SiteIdAsync( live, siteCode );
		var changes = new List<TableChanges>();

		foreach ( var table in Tables )
		{
			var columns = await ColumnsAsync( live, table.Name );
			var compared = table.Name == nameof( Site ) ? columns.Except( SiteColumnsKept ).ToList() : columns.Where( c => c != "Id" ).ToList();
			var differs = string.Join( " OR ", compared.Select( c => $"d.\"{c}\" IS NOT l.\"{c}\"" ) );
			var softDeleted = table.SoftDeletes ? "d.IsDeleted = 1 AND l.IsDeleted = 0" : "0";
			var both = $"FROM draft.\"{table.Name}\" d JOIN main.\"{table.Name}\" l ON l.Id = d.Id WHERE {Owner( table, "d", "draft" )} = $site";

			var added = await ScalarAsync( live, $"SELECT count(*) FROM draft.\"{table.Name}\" r WHERE {Owner( table, "r", "draft" )} = $site AND r.Id NOT IN ( SELECT Id FROM main.\"{table.Name}\" )", ( "$site", siteId ) );
			var removed = await ScalarAsync( live, $"SELECT count(*) FROM main.\"{table.Name}\" r WHERE {Owner( table, "r", "main" )} = $site AND r.Id NOT IN ( SELECT Id FROM draft.\"{table.Name}\" )", ( "$site", siteId ) )
				+ await ScalarAsync( live, $"SELECT count(*) {both} AND {softDeleted}", ( "$site", siteId ) );
			var changed = await ScalarAsync( live, $"SELECT count(*) {both} AND NOT ( {softDeleted} ) AND ( {differs} )", ( "$site", siteId ) );

			if ( added + changed + removed > 0 )
			{
				changes.Add( new( table.Label, (int)added, (int)changed, (int)removed ) );
			}
		}

		return changes;
	}

	/// <summary>
	/// Backs up live, then in one transaction replaces live's brochure rows for the site with the draft's, adds the draft's History,
	/// and takes the site out of the mode; then deletes the draft.
	/// </summary>
	/// <returns>What changed, as <see cref="ChangesAsync"/> reported it just before.</returns>
	/// <exception cref="InvalidOperationException">The draft is missing, or a row it added has an id live has given another site's row.</exception>
	public async Task<IReadOnlyList<TableChanges>> ApplyAsync( string siteCode )
	{
		if ( !Exists( siteCode ) ) throw new InvalidOperationException( $"There's no {siteCode} draft to apply." );

		var changes = await ChangesAsync( siteCode );
		var backups = Path.Combine( DataPath, "backups" );
		Directory.CreateDirectory( backups );
		PruneBackups( backups );
		var backup = Path.Combine( backups, $"rtc.{ClubTime.Now( time ).ToString( "yyyyMMdd-HHmmss", CultureInfo.InvariantCulture )}.before-{siteCode}-apply.db" );

		await using ( var connection = await OpenWithDraftAsync( siteCode ) )
		{
			await ExecuteAsync( connection, "VACUUM INTO $path", ( "$path", backup ) );

			var siteId = await SiteIdAsync( connection, siteCode );
			await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync();

			var households = await ScalarAsync( connection, """
				SELECT count(*) FROM main.Membership m
				LEFT JOIN draft.MembershipDue d ON d.Id = m.MembershipDueId AND d.SiteId = m.SiteId
				WHERE m.SiteId = $site AND (m.IsPrimary = 1 OR m.PrimaryMemberId IS NOT NULL) AND (d.Id IS NULL OR d.CoversHousehold = 0)
				""", ( "$site", siteId ) );
			if ( households > 0 ) throw new InvalidOperationException( "A membership in this draft no longer covers a household that still has members. Keep Covers a Household on, or move those members before applying." );

			foreach ( var table in Tables.Skip( 1 ) )
			{
				var clashes = await ScalarAsync( connection,
					$"SELECT count(*) FROM draft.\"{table.Name}\" d JOIN main.\"{table.Name}\" l ON l.Id = d.Id WHERE {Owner( table, "d", "draft" )} = $site AND {Owner( table, "l", "main" )} IS NOT $site",
					( "$site", siteId )
				);

				if ( clashes > 0 ) throw new InvalidOperationException( $"{clashes} {table.Label.ToLowerInvariant()} in the {siteCode} draft have ids live gave to another site's rows." );
			}

			foreach ( var table in Tables.Skip( 1 ).Reverse() )
			{
				await ExecuteAsync( connection, $"DELETE FROM main.\"{table.Name}\" AS r WHERE {Owner( table, "r", "main" )} = $site AND r.Id NOT IN ( SELECT Id FROM draft.\"{table.Name}\" )", ( "$site", siteId ) );
			}

			var siteColumns = ( await ColumnsAsync( connection, nameof( Site ) ) ).Except( SiteColumnsKept ).Select( c => $"\"{c}\"" ).ToList();
			await ExecuteAsync( connection,
				$"UPDATE main.Site SET ( {string.Join( ", ", siteColumns )} ) = ( SELECT {string.Join( ", ", siteColumns )} FROM draft.Site WHERE Id = $site ), MaintenanceStartedAt = NULL WHERE Id = $site",
				( "$site", siteId )
			);

			foreach ( var table in Tables.Skip( 1 ) )
			{
				var columns = ( await ColumnsAsync( connection, table.Name ) ).Select( c => $"\"{c}\"" ).ToList();
				var list = string.Join( ", ", columns );
				var updates = string.Join( ", ", columns.Where( c => c != "\"Id\"" ).Select( c => $"{c} = excluded.{c}" ) );

				await ExecuteAsync( connection,
					$"INSERT INTO main.\"{table.Name}\" ( {list} ) SELECT {list} FROM draft.\"{table.Name}\" AS r WHERE {Owner( table, "r", "draft" )} = $site ON CONFLICT ( Id ) DO UPDATE SET {updates}",
					( "$site", siteId )
				);
			}

			var historyColumns = string.Join( ", ", ( await ColumnsAsync( connection, nameof( ContentHistory ) ) ).Where( c => c != "Id" ).Select( c => $"\"{c}\"" ) );
			await ExecuteAsync( connection,
				$"INSERT INTO main.ContentHistory ( {historyColumns} ) SELECT {historyColumns} FROM draft.ContentHistory WHERE SiteId = $site AND Id NOT IN ( SELECT Id FROM main.ContentHistory ) ORDER BY Id",
				( "$site", siteId )
			);
			await ExecuteAsync( connection, $"DELETE FROM main.\"{nameof( MaintenanceCheck )}\" WHERE SiteId = $site", ( "$site", siteId ) );

			await transaction.CommitAsync();
			await ExecuteAsync( connection, "DETACH DATABASE draft" );
		}

		values.Clear();

		LogDraftApplied( siteCode, backup );
		Discard( siteCode );

		return changes;
	}

	/// <summary>
	/// Copies live's rows for these images into every open draft, same ids, so a draft's photo lists can use a new upload and see edits;
	/// a deleted image's list entries in the draft go inactive, as on live.
	/// </summary>
	public Task SyncMediaFilesAsync( IReadOnlyCollection<int> ids ) =>
		SyncRowsAsync( nameof( MediaFile ), ids, idList => $"UPDATE main.\"{nameof( Photo )}\" SET Active = 0 WHERE MediaFileId IN ( SELECT Id FROM live.\"{nameof( MediaFile )}\" WHERE IsDeleted = 1 AND Id IN ( {idList} ) )" );

	/// <summary>Copies live's rows for these documents into every open draft, same ids, so a draft's Brochure can use a new upload and sees edits.</summary>
	public Task SyncDocumentsAsync( IReadOnlyCollection<int> ids ) => SyncRowsAsync( nameof( Document ), ids, null );

	/// <param name="after">SQL to run in each draft after the copy, given the id list; null for none.</param>
	private async Task SyncRowsAsync( string table, IReadOnlyCollection<int> ids, Func<string, string>? after )
	{
		if ( ids.Count == 0 ) return;

		var idList = string.Join( ", ", ids.Select( id => id.ToString( CultureInfo.InvariantCulture ) ) );

		foreach ( var path in Directory.EnumerateFiles( DataPath, $"{DraftPrefix}*{DraftSuffix}" ) )
		{
			await using var draft = await OpenAsync( path );
			await ExecuteAsync( draft, "ATTACH DATABASE $path AS live", ( "$path", LivePath ) );

			var columns = ( await ColumnsAsync( draft, table ) ).Select( c => $"\"{c}\"" ).ToList();
			var list = string.Join( ", ", columns );
			var updates = string.Join( ", ", columns.Where( c => c != "\"Id\"" ).Select( c => $"{c} = excluded.{c}" ) );

			// An upsert, not INSERT OR REPLACE: a replace deletes the row first, which would cascade to the draft rows that point at it.
			await ExecuteAsync( draft, $"INSERT INTO main.\"{table}\" ( {list} ) SELECT {list} FROM live.\"{table}\" WHERE Id IN ( {idList} ) ON CONFLICT ( Id ) DO UPDATE SET {updates}" );

			if ( after is not null )
			{
				await ExecuteAsync( draft, after( idList ) );
			}

			await ExecuteAsync( draft, "DETACH DATABASE live" );
		}
	}

	/// <returns>The draft's latest save for the site, or null when it has none or there's no draft.</returns>
	public async Task<(DateTime At, string By)?> LastChangeAsync( string siteCode )
	{
		if ( !Exists( siteCode ) ) return null;

		await using var connection = await OpenWithDraftAsync( siteCode );
		await using var command = Command( connection,
			"SELECT ChangedAt, ChangedBy FROM draft.ContentHistory WHERE SiteId = ( SELECT Id FROM main.Site WHERE Code = $code ) AND Id NOT IN ( SELECT Id FROM main.ContentHistory ) ORDER BY ChangedAt DESC LIMIT 1",
			[ ( "$code", siteCode ) ]
		);
		await using var reader = await command.ExecuteReaderAsync();

		return await reader.ReadAsync() ? ( reader.GetDateTime( 0 ), reader.GetString( 1 ) ) : null;
	}

	private string LivePath => Path.Combine( DataPath, LiveFileName );

	private void PruneBackups( string backups )
	{
		var cutoff = time.GetUtcNow().UtcDateTime.AddYears( -1 );

		foreach ( var file in Directory.EnumerateFiles( backups, $"rtc.*{DraftSuffix}" ).Where( f => File.GetLastWriteTimeUtc( f ) < cutoff ) )
		{
			File.Delete( file );
			LogBackupPruned( file );
		}
	}

	private IEnumerable<string> OtherDraftPaths( string siteCode ) =>
		Directory.EnumerateFiles( DataPath, $"{DraftPrefix}*{DraftSuffix}" ).Where( p => !string.Equals( p, PathFor( siteCode ), StringComparison.OrdinalIgnoreCase ) );

	private static string Owner( DraftedTable table, string alias, string schema ) =>
		string.Format( CultureInfo.InvariantCulture, table.Owner, schema, alias );

	/// <remarks>Unpooled, so an attached draft never stays open in the pool and its file can be deleted.</remarks>
	private static async Task<SqliteConnection> OpenAsync( string path )
	{
		var connection = new SqliteConnection( new SqliteConnectionStringBuilder { DataSource = path, Pooling = false, ForeignKeys = true }.ToString() );
		await connection.OpenAsync();
		return connection;
	}

	/// <returns>Live, with the site's draft attached as <c>draft</c>.</returns>
	private async Task<SqliteConnection> OpenWithDraftAsync( string siteCode )
	{
		var connection = await OpenAsync( LivePath );
		await ExecuteAsync( connection, "ATTACH DATABASE $path AS draft", ( "$path", PathFor( siteCode ) ) );
		return connection;
	}

	private static async Task<long> SiteIdAsync( SqliteConnection connection, string siteCode ) =>
		await ScalarAsync( connection, "SELECT Id FROM main.Site WHERE Code = $code", ( "$code", siteCode ) );

	private static async Task<IReadOnlyList<string>> ColumnsAsync( SqliteConnection connection, string table )
	{
		await using var command = connection.CreateCommand();
		command.CommandText = $"SELECT name FROM pragma_table_info( '{table}', 'main' ) ORDER BY cid";
		await using var reader = await command.ExecuteReaderAsync();
		var columns = new List<string>();

		while ( await reader.ReadAsync() )
		{
			columns.Add( reader.GetString( 0 ) );
		}

		return columns;
	}

	private static async Task<int> ExecuteAsync( SqliteConnection connection, string sql, params ( string Name, object Value )[] parameters )
	{
		await using var command = Command( connection, sql, parameters );
		return await command.ExecuteNonQueryAsync();
	}

	private static async Task<long> ScalarAsync( SqliteConnection connection, string sql, params ( string Name, object Value )[] parameters )
	{
		await using var command = Command( connection, sql, parameters );
		return Convert.ToInt64( await command.ExecuteScalarAsync() ?? 0L, CultureInfo.InvariantCulture );
	}

	private static SqliteCommand Command( SqliteConnection connection, string sql, ( string Name, object Value )[] parameters )
	{
		var command = connection.CreateCommand();
		command.CommandText = sql;

		foreach ( var ( name, value ) in parameters )
		{
			command.Parameters.AddWithValue( name, value );
		}

		return command;
	}

	[LoggerMessage( Level = LogLevel.Debug, Message = "Created the {site} brochure draft" )]
	private partial void LogDraftCreated( string site );

	[LoggerMessage( Level = LogLevel.Debug, Message = "Deleted the {site} brochure draft" )]
	private partial void LogDraftDeleted( string site );

	[LoggerMessage( Level = LogLevel.Debug, Message = "Applied the {site} brochure draft; live was backed up to {backup}" )]
	private partial void LogDraftApplied( string site, string backup );

	[LoggerMessage( Level = LogLevel.Debug, Message = "Deleted the backup {backup}, a year old" )]
	private partial void LogBackupPruned( string backup );
}
