using Rtc.Import.Report;

namespace Rtc.Import.Tables;

/// <summary>With <c>Import:SampleData</c> on, made-up PCT groups for the sample bookings, each of four seeded members who aren't guests (RTC-04 "PCT groups").</summary>
public static class PctGroupSeed
{
	private sealed record Sample( string SiteCode, string Name, bool DisplayName );

	private static readonly Sample[] Samples =
	[
		new( "indoor", "Hanson Group", true ),
		new( "indoor", "Tuesday Night Doubles", true ),
		new( "indoor", "Morning Regulars", false ),
		new( "outdoor", "Evening Ladies", true )
	];

	private const int MembersPerGroup = 4;

	/// <summary>Call once the members are saved, since a group holds their ids.</summary>
	/// <returns>The groups by name.</returns>
	public static IReadOnlyDictionary<string, PctGroup> Seed( IReadOnlyList<SeededMember> members, IReadOnlyList<Site> sites, RtcDbContext db, ImportReport report )
	{
		var table = report.Table( "PctGroup (sample)", sourceRows: null, "Site", "Name", "DisplayName", "Members" );
		var pool = members.Where( m => !m.Guest ).Select( m => m.Member ).ToList();
		var groups = new Dictionary<string, PctGroup>();

		for ( var i = 0; i < Samples.Length; i++ )
		{
			var sample = Samples[ i ];
			var picked = pool.Skip( i * MembersPerGroup ).Take( MembersPerGroup ).ToList();
			var group = new PctGroup
			{
				SiteId = sites.Single( s => s.Code == sample.SiteCode ).Id,
				Name = sample.Name,
				DisplayName = sample.DisplayName,
				Members = [ .. picked.Select( m => new PctGroupMember { MemberId = m.Id } ) ]
			};

			db.PctGroups.Add( group );
			groups[ group.Name ] = group;
			table.Row( sample.SiteCode, group.Name, group.DisplayName, string.Join( ", ", picked.Select( m => $"{m.FirstName} {m.LastName}" ) ) );
		}

		return groups;
	}
}
