using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Employees;

namespace Rtc.Web.Pages.Admin.Accounting;

/// <summary>Marks staff log rows processed, or not.</summary>
public static class Processing
{
	private const int UniqueViolation = 2067;

	/// <summary>Marks the row; a private lesson read from its booking is saved as a copy, so a later booking change can't alter what was paid.</summary>
	public static void Mark( RtcDbContext db, StaffLogEntry entry, StaffLog.Person person, DateTime now )
	{
		entry.ProcessedAt = now;
		entry.ProcessedBy = person.Email;
		if ( entry.Id == 0 )
		{
			entry.CreatedAt = now;
			db.Add( entry );
		}
	}

	/// <summary>Unmarks the row; a private lesson's copy is deleted, so its booking lists it again if there still is one.</summary>
	public static void Unmark( RtcDbContext db, StaffLogEntry entry )
	{
		if ( IsLesson( entry ) ) db.Remove( entry );
		else ( entry.ProcessedAt, entry.ProcessedBy ) = ( null, null );
	}

	/// <returns>True for a private lesson, which has a saved row only while processed.</returns>
	public static bool IsLesson( StaffLogEntry entry ) => entry is TeachingEntry { Kind: TeachingKind.Private };

	/// <returns>False when someone else changed or marked a row first; nothing saves.</returns>
	public static async Task<bool> TrySaveAsync( RtcDbContext db )
	{
		try
		{
			return await StaffLog.TrySaveAsync( db );
		}
		catch ( DbUpdateException e ) when ( IsDuplicate( e ) )
		{
			return false;
		}
	}

	/// <returns>True when someone else saved the same lesson's copy first.</returns>
	public static bool IsDuplicate( DbUpdateException e ) => e.InnerException is SqliteException { SqliteExtendedErrorCode: UniqueViolation };
}
