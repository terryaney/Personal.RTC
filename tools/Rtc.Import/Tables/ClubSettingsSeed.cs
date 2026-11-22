using Rtc.Import.Report;

namespace Rtc.Import.Tables;

public static class ClubSettingsSeed
{
	/// <summary>The one row, with Current Season on Auto.</summary>
	public static void Seed( RtcDbContext db, ImportReport report )
	{
		var table = report.Table( "ClubSettings", sourceRows: null, "CurrentSeason" );
		db.ClubSettings.Add( new ClubSettings() );
		table.Row( "Auto" );
	}
}
