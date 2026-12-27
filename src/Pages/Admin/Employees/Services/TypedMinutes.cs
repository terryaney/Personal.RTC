using System.Globalization;

namespace Rtc.Web.Pages.Admin.Employees;

/// <summary>Minutes taught as staff type them: a whole number, or blank for the full class.</summary>
public static class TypedMinutes
{
	/// <summary>The most one Other Teaching row takes, 12 hours.</summary>
	public const int MostOther = 720;

	/// <param name="full">The class's length; null for Other Teaching, which can't be blank.</param>
	/// <returns>The minutes, or the problem with what was typed.</returns>
	public static (int? Minutes, string? Problem) Read( string? text, int? full )
	{
		if ( full is not null && string.IsNullOrWhiteSpace( text ) ) return ( full, null );

		var most = full ?? MostOther;
		return int.TryParse( text?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var minutes ) && minutes >= 1 && minutes <= most
			? ( minutes, null )
			: ( null, $"Type minutes from 1 to {most}." );
	}
}
