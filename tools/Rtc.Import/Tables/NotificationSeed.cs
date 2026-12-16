using Rtc.Import.Report;

namespace Rtc.Import.Tables;

/// <summary>One row per booking email, and the signature, with <see cref="NotificationTexts.Defaults"/> wording.</summary>
public static class NotificationSeed
{
	public static void Seed( RtcDbContext db, ImportReport report )
	{
		var table = report.Table( "Notification", sourceRows: null, "Kind", "Subject" );

		foreach ( var notification in NotificationTexts.Defaults() )
		{
			db.Notifications.Add( notification );
			table.Row( notification.Kind.ToString(), notification.Subject );
		}
	}
}
