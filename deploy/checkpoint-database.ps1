param( [ValidateNotNullOrEmpty()][string]$Database = '.\rtc.db' )

$ErrorActionPreference = 'Stop'

$sqlite = Get-Command sqlite3 -CommandType Application -ErrorAction SilentlyContinue
if ( -not $sqlite ) {
	throw 'sqlite3 is required. Install the SQLite command-line tools and add sqlite3 to PATH.'
}

$result = & $sqlite -batch -bail -csv -noheader -ifexists -init NUL $Database 'PRAGMA main.wal_checkpoint(TRUNCATE);'
if ( $LASTEXITCODE -ne 0 ) {
	throw "sqlite3 failed to checkpoint '$Database' (exit code $LASTEXITCODE)."
}

switch -Regex ( $result -join "`n" ) {
	'^1,\d+,\d+$' { throw 'The database is busy. Stop Rtc.Web or its IIS app pool, close any database viewers, and retry.' }
	'^0,-1,-1$' { Write-Host "No WAL to checkpoint: $Database" }
	'^0,0,0$' { Write-Host "WAL checkpoint complete: $Database" }
	default { throw "Unexpected SQLite checkpoint result for '${Database}': $result" }
}

if ( ( Test-Path -LiteralPath "$Database-wal" ) -or ( Test-Path -LiteralPath "$Database-shm" ) ) {
	Write-Warning 'SQLite sidecar files remain. Close any other database connections and retry.'
}
