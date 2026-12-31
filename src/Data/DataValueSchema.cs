using Microsoft.Data.Sqlite;

namespace Rtc.Web.Data;

internal static class DataValueSchema
{
	public static async Task UpgradeAsync( string dataPath )
	{
		if ( !Directory.Exists( dataPath ) ) return;

		foreach ( var path in Directory.EnumerateFiles( dataPath, "rtc.draft.*.db" ).Prepend( Path.Combine( dataPath, BrochureDrafts.LiveFileName ) ) )
		{
			if ( !File.Exists( path ) ) continue;

			await using var connection = new SqliteConnection( new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadWrite }.ToString() );
			await connection.OpenAsync();
			await using var transaction = connection.BeginTransaction();
			await using var command = connection.CreateCommand();
			command.Transaction = transaction;
			command.Parameters.Add( "$table", SqliteType.Text );

			foreach ( var table in new[] { nameof( SiteSeason ), nameof( SiteProgram ) } )
			{
				command.Parameters[ "$table" ].Value = table;
				command.CommandText = "SELECT count(*) FROM pragma_table_info($table) HAVING count(*) > 0 AND count(CASE WHEN name = 'Key' THEN 1 END) = 0";
				if ( await command.ExecuteScalarAsync() is null ) continue;

				command.CommandText = table == nameof( SiteProgram )
					? $"ALTER TABLE \"{table}\" ADD COLUMN \"Key\" TEXT; CREATE UNIQUE INDEX \"IX_{table}_SiteId_Key\" ON \"{table}\" (SiteId, \"Key\") WHERE IsDeleted = 0;"
					: $"ALTER TABLE \"{table}\" ADD COLUMN \"Key\" TEXT;";
				await command.ExecuteNonQueryAsync();
			}

			command.Parameters[ "$table" ].Value = nameof( BookingPlayer );
			command.CommandText = "SELECT count(*) FROM pragma_table_info($table) HAVING count(*) > 0 AND count(CASE WHEN name = 'PaidByMemberId' THEN 1 END) = 0";
			if ( await command.ExecuteScalarAsync() is not null )
			{
				command.CommandText = """
					ALTER TABLE "BookingPlayer" ADD COLUMN "PaidByMemberId" INTEGER NULL REFERENCES "Member" ("Id") ON DELETE RESTRICT;
					CREATE INDEX "IX_BookingPlayer_PaidByMemberId" ON "BookingPlayer" ("PaidByMemberId");
					""";
				await command.ExecuteNonQueryAsync();
			}

			command.CommandText = $"DROP INDEX IF EXISTS \"IX_{nameof( SiteSeason )}_SiteId_Key\";";
			await command.ExecuteNonQueryAsync();

			await transaction.CommitAsync();
		}
	}
}
