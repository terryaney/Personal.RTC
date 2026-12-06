namespace Rtc.Web.Infrastructure;

/// <summary>Tells an editor whether a save has anything to write.</summary>
public static class SaveChanges
{
	/// <summary>The success message for a save that changed no field; the checklist prompt doesn't follow it.</summary>
	public const string NothingChanged = "Nothing changed.";

	/// <returns>True when the tracked rows hold an added, modified or deleted row.</returns>
	public static bool Any( RtcDbContext db )
	{
		db.ChangeTracker.DetectChanges();
		return db.ChangeTracker.HasChanges();
	}
}
