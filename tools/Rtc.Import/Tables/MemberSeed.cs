using Microsoft.EntityFrameworkCore;
using Rtc.Import.Report;

namespace Rtc.Import.Tables;

/// <summary>An imported member; <paramref name="Bookings"/> weights how often they play in the sample bookings (0 for every members.csv row).</summary>
public sealed record SeededMember( Member Member, int Bookings, bool Guest, bool NoCharge );

/// <summary>Terry's own test members on every import, and the mock households added by <c>--sample-households</c>.</summary>
public static class MemberSeed
{
	private static DateTime Now() => Rtc.Web.Infrastructure.ClubTime.Now( TimeProvider.System );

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
}
