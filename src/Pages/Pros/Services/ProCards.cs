using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.Pros;

/// <summary>The pros the public site shows, as cards for Our Pros, a pro's page and Private Lessons.</summary>
public static partial class ProCards
{
	/// <summary>A row on Our Pros (<c>Shared/Public/_ProRows</c>).</summary>
	/// <param name="Teaching">The Bio's Teaching Experience section; null when it has none.</param>
	public sealed record Row( ProCard Card, ProBio.Section? Teaching );

	/// <returns>Active pros not deleted that have a Bio, in admin order, with their photos; an active pro with no Bio is still an instructor for a Private Lesson.</returns>
	public static async Task<IReadOnlyList<Pro>> ActiveAsync( RtcDbContext db ) =>
		await db.Pros.AsNoTracking()
			.Include( p => p.Photo )
			.Where( p => p.Active && !p.IsDeleted && p.Bio != null && p.Bio != "" )
			.OrderBy( p => p.Sort ).ThenBy( p => p.Id )
			.ToListAsync();

	public static ProCard For( Pro pro, bool isCurrent = false ) => new(
		DisplayName( pro.Name ),
		"~/pros/" + pro.Slug,
		pro.Photo is { IsDeleted: false } photo ? "~/" + photo.FilePath : null,
		!string.IsNullOrWhiteSpace( pro.Role ) ? pro.Role : pro.StartYear is { } year ? $"Since {year}" : null,
		isCurrent,
		pro.Photo is { IsDeleted: false } focused ? focused.Focus : null
	);

	/// <returns>The name with a nickname's straight quotes made curly: Kornelia “Korni” Staniszewska.</returns>
	public static string DisplayName( string name ) => NicknamePattern().Replace( name, "“$1”" );

	/// <returns>"Korni" for Kornelia "Korni" Staniszewska, else the name's first word.</returns>
	public static string FirstName( string name ) =>
		NicknamePattern().Match( name ) is { Success: true } nickname ? nickname.Groups[ 1 ].Value : name.Trim().Split( ' ' )[ 0 ];

	[GeneratedRegex( "\"([^\"]+)\"" )]
	private static partial Regex NicknamePattern();
}
