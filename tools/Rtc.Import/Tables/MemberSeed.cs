using System.Text.Json;
using System.Text.RegularExpressions;
using Rtc.Import.Report;

namespace Rtc.Import.Tables;

/// <summary>A seeded member and how many bookings the prototype gave them, which weights how often they play in the sample bookings.</summary>
public sealed record SeededMember( Member Member, int Bookings );

/// <summary>The made-up members in the approved prototype's <c>memberData</c> JSON (RTC-07, 2026-11-25).</summary>
public static partial class MemberSeed
{
	private sealed record PrototypeMember( string Name, string? Email, bool NoCharge, bool DisplayMyName, int Bookings, bool Guest );

	public static IReadOnlyList<SeededMember> Seed( string prototypePath, RtcDbContext db, ImportReport report )
	{
		var html = File.ReadAllText( prototypePath );
		var match = MemberData().Match( html );
		if ( !match.Success ) throw new InvalidOperationException( $"No memberData script block in {prototypePath}." );

		var source = JsonSerializer.Deserialize<List<PrototypeMember>>( match.Groups[ "json" ].Value, new JsonSerializerOptions( JsonSerializerDefaults.Web ) ) ?? [];
		var table = report.Table( "Member", source.Count, "FirstName", "LastName", "Email", "NoCharge", "DisplayMyName", "IsGuest" );
		var seeded = new List<SeededMember>();

		foreach ( var row in source )
		{
			var space = row.Name.LastIndexOf( ' ' );
			var member = new Member
			{
				FirstName = row.Name[ ..space ],
				LastName = row.Name[ ( space + 1 ).. ],
				Email = row.Email,
				NoCharge = row.NoCharge,
				DisplayMyName = row.DisplayMyName,
				IsGuest = row.Guest,
				Active = true
			};

			db.Members.Add( member );
			seeded.Add( new SeededMember( member, row.Bookings ) );
			table.Row( member.FirstName, member.LastName, member.Email, member.NoCharge, member.DisplayMyName, member.IsGuest );
		}

		return seeded;
	}

	[GeneratedRegex( """<script type="application/json" id="memberData">(?<json>.*?)</script>""", RegexOptions.Singleline )]
	private static partial Regex MemberData();
}
