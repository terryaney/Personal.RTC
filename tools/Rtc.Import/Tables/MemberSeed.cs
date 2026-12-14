using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Rtc.Import.Report;

namespace Rtc.Import.Tables;

/// <summary>A seeded member and how many bookings the prototype gave them, which weights how often they play in the sample bookings.</summary>
public sealed record SeededMember( Member Member, int Bookings, bool Guest, bool NoCharge );

/// <summary>The made-up members in the approved prototype's <c>memberData</c> JSON (RTC-07, 2026-11-25).</summary>
public static partial class MemberSeed
{
	private sealed record PrototypeMember( string Name, string? Email, bool NoCharge, int Bookings, bool Guest );

	public static IReadOnlyList<SeededMember> Seed( string prototypePath, RtcDbContext db, ImportReport report )
	{
		var html = File.ReadAllText( prototypePath );
		var match = MemberData().Match( html );
		if ( !match.Success ) throw new InvalidOperationException( $"No memberData script block in {prototypePath}." );

		var source = JsonSerializer.Deserialize<List<PrototypeMember>>( match.Groups[ "json" ].Value, new JsonSerializerOptions( JsonSerializerDefaults.Web ) ) ?? [];
		var table = report.Table( "Member", source.Count, "FirstName", "LastName", "Email", "NoCharge", "IsGuest" );
		var seeded = new List<SeededMember>();

		foreach ( var row in source )
		{
			var space = row.Name.LastIndexOf( ' ' );
			var member = new Member
			{
				FirstName = row.Name[ ..space ],
				LastName = row.Name[ ( space + 1 ).. ],
				Email = row.Email,
				CreatedAt = Now(),
			};

			db.Members.Add( member );
			seeded.Add( new SeededMember( member, row.Bookings, row.Guest, row.NoCharge ) );
			table.Row( member.FirstName, member.LastName, member.Email, row.NoCharge, row.Guest );
		}

		return seeded;
	}

	private static DateTime Now() => Rtc.Web.Infrastructure.ClubTime.Now( TimeProvider.System );

	public static void SeedMemberships( IReadOnlyList<SeededMember> members, IReadOnlyList<MembershipDue> dues, RtcDbContext db )
	{
		var index = 0;
		foreach ( var seeded in members.Where( m => !m.Guest ) )
		{
			foreach ( var siteDues in dues.GroupBy( d => d.SiteId ) )
			{
				var choices = siteDues.Where( d => !d.CoversHousehold ).ToList();
				if ( choices.Count == 0 ) choices = siteDues.ToList();
				var due = choices[ index % choices.Count ];
				db.Memberships.Add( new Membership { Member = seeded.Member, SiteId = siteDues.Key, MembershipDueId = due.Id, IsPrimary = due.CoversHousehold, NoCharge = seeded.NoCharge, CreatedAt = Now(), UpdatedAt = Now() } );
			}
			index++;
		}
	}

	public static async Task SeedTerryAsync( RtcDbContext db, ImportReport report, CancellationToken cancellationToken )
	{
		var dues = await db.MembershipDues.Include( d => d.Site )
			.Where( d => d.Site.Code == "indoor" && d.Label == "Individual" || d.Site.Code == "outdoor" && d.Label == "Adult" )
			.ToListAsync( cancellationToken );
		if ( dues.Count != 2 ) throw new InvalidOperationException( "Terry's membership needs the Indoor Individual and Outdoor Adult dues." );

		Member[] people =
		[
			new() { FirstName = "Terry", LastName = "Aney", Email = "terry.aney@icloud.com", Phone = "507-250-3392", CreatedAt = Now() },
			new() { FirstName = "Tom", LastName = "Aney", Email = "tom.aney@gmail.com", Phone = "507-250-3392", CreatedAt = Now() }
		];
		foreach ( var person in people )
		{
			db.Members.Add( person );
			foreach ( var due in dues )
			{
				db.Memberships.Add( new Membership { Member = person, SiteId = due.SiteId, MembershipDueId = due.Id, NoCharge = true, CreatedAt = Now(), UpdatedAt = Now() } );
			}
		}
		await db.SaveChangesAsync( cancellationToken );
		var table = report.Table( "Terry's test members", people.Length * dues.Count, "Member", "Site", "Due", "NoCharge" );
		foreach ( var person in people )
		{
			foreach ( var due in dues ) table.Row( $"{person.FirstName} {person.LastName}", due.Site.Name, due.Label, true );
		}
	}

	public static async Task<int> SeedHouseholdsAsync( RtcDbContext db, CancellationToken cancellationToken )
	{
		var households = new (string LastName, string IndoorDue, string Phone, string[] FirstNames)[]
		{
			( "Reed", "Family", "507-555-0101", [ "Morgan", "Jordan", "Avery", "Quinn" ] ),
			( "Bennett", "Couple", "507-555-0102", [ "Casey", "Taylor" ] ),
			( "Ellis", "Senior Couple", "507-555-0103", [ "Robin", "Jamie" ] )
		};
		await using var transaction = await db.Database.BeginTransactionAsync( cancellationToken );
		var dues = await db.MembershipDues.Include( d => d.Site ).Where( d => d.CoversHousehold ).ToListAsync( cancellationToken );
		var added = 0;
		foreach ( var household in households )
		{
			var people = household.FirstNames.Select( first => new Member
			{
				FirstName = first, LastName = household.LastName,
				Email = $"{first}.{household.LastName}.household@example.test".ToLowerInvariant(),
				Phone = household.Phone, CreatedAt = Now()
			} ).ToList();
			var emails = people.Select( m => m.Email ).ToList();
			var existing = await db.Members.Where( m => emails.Contains( m.Email ) ).Select( m => m.Email ).ToListAsync( cancellationToken );
			if ( existing.Count == people.Count && existing.Distinct().Count() == people.Count ) continue;
			if ( existing.Count > 0 ) throw new InvalidOperationException( $"The mock {household.LastName} household already partially exists. Review it before seeding again; no household changes were saved." );

			var indoor = dues.SingleOrDefault( d => d.Site.Code == "indoor" && d.Label == household.IndoorDue )
				?? throw new InvalidOperationException( $"The Indoor {household.IndoorDue} due must cover a household before adding mock members." );
			var outdoor = dues.SingleOrDefault( d => d.Site.Code == "outdoor" && d.Label == "Family" )
				?? throw new InvalidOperationException( "The Outdoor Family due must cover a household before adding mock members." );
			db.Members.AddRange( people );
			foreach ( var person in people )
			{
				foreach ( var due in new[] { indoor, outdoor } )
				{
					db.Memberships.Add( new Membership
					{
						Member = person, SiteId = due.SiteId, MembershipDueId = due.Id,
						IsPrimary = person == people[ 0 ],
						PrimaryMember = person == people[ 0 ] ? null : people[ 0 ],
						CreatedAt = Now(), UpdatedAt = Now()
					} );
				}
			}
			added += people.Count;
		}
		await db.SaveChangesAsync( cancellationToken );
		await transaction.CommitAsync( cancellationToken );
		return added;
	}

	[GeneratedRegex( """<script type="application/json" id="memberData">(?<json>.*?)</script>""", RegexOptions.Singleline )]
	private static partial Regex MemberData();
}
