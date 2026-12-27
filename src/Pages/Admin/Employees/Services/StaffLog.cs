using System.Security.Claims;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Admin.Employees;

/// <summary>What every staff log shares: who is logging, and saves that refuse a row accounting has processed.</summary>
public static class StaffLog
{
	/// <summary>What accounting sees when a row changed under it; staff are told it was processed.</summary>
	public const string Changed = "Someone else just changed this row. Reload the page to see it.";

	/// <param name="Email">Always from the sign-in, never from a form.</param>
	public sealed record Person( string Email, string Name )
	{
		public static Person From( ClaimsPrincipal user ) => new( user.FindFirstValue( ClaimTypes.Email )!, user.Identity!.Name! );
	}

	public static void Touch( StaffLogEntry entry, Person person, DateTime now )
	{
		entry.UpdatedAt = now;
		entry.UpdatedBy = person.Email;
	}

	/// <returns>False when accounting processed a row first.</returns>
	public static async Task<bool> TrySaveAsync( RtcDbContext db )
	{
		try
		{
			await db.SaveChangesAsync();
			return true;
		}
		catch ( DbUpdateConcurrencyException )
		{
			return false;
		}
	}

	/// <returns>False when accounting processed the row first.</returns>
	public static async Task<bool> DeleteAsync( RtcDbContext db, StaffLogEntry entry )
	{
		if ( entry.ProcessedAt is not null ) return false;

		db.Remove( entry );
		return await TrySaveAsync( db );
	}
}
