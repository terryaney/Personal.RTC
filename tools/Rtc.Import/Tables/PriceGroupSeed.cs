using Rtc.Import.Report;
using Rtc.Import.Source;

namespace Rtc.Import.Tables;

public sealed record SeededPriceGroups( PriceGroup StringingServices, PriceGroup Strings, PriceGroup PrivateLessons, PriceGroup Parties, PriceGroup BirthdayParties );

public static class PriceGroupSeed
{
	private const string PrivatesBody =
		"Book a private lesson, or a semi-private lesson for two, with any of our teaching pros. It's the quickest way to sharpen your technique and strategy, or to find the extra edge you've been looking for. Lessons are open to juniors and adults, for 30 minutes or a full hour.";

	private const string PartiesBody =
		"""
		The Indoor and Outdoor sites are great places for your next party: a birthday, a business outing or a get-together with friends. Both have plenty of room for food and drinks, with a view of the courts while your group plays.

		We can help arrange food, organize round-robin play, and provide pros for instruction and games. Non-players are welcome too; they can watch the tennis while they eat and socialize.

		You can rent part or all of a site. Contact the site you'd like to rent for details.
		""";

	private const string BirthdaysBody =
		"""
		**Anyone can host a birthday party here, members or not.**

		- One hour of on-court fun led by our staff, with rackets provided
		- Ages 5 and up; no tennis experience needed
		- Club space for opening gifts and treats after court time
		""";

	public static SeededPriceGroups Seed( RtcSettings source, SeededSites sites, RtcDbContext db, ImportReport report )
	{
		var groups = new SeededPriceGroups(
			New( "Stringing Services", 1 ),
			New( "Strings", 2 ),
			Service( "Private Lessons", PriceGroup.PrivatesCode, PrivatesBody, 3 ),
			Service( "Parties", PriceGroup.PartiesCode, PartiesBody, 4 ),
			Service( "Birthday Parties", PriceGroup.BirthdaysCode, BirthdaysBody, 5 ) );

		var table = report.Table( "PriceGroup", sourceRows: null, "Site", "Sort", "Name", "Code", "Body" );
		foreach ( var group in new[] { groups.StringingServices, groups.Strings, groups.PrivateLessons, groups.Parties, groups.BirthdayParties } )
		{
			db.PriceGroups.Add( group );
			table.Row( "Indoor", group.Sort, group.Name, group.Code, group.Code is null ? null : "RTC-11 approved copy" );
		}

		foreach ( var ( key, block, group ) in new[] { ( "Privates", source.Privates, groups.PrivateLessons ), ( "Parties", source.Parties, groups.Parties ), ( "Birthdays", source.Birthdays, groups.BirthdayParties ) } )
		{
			table.Moved( $"{key} Summary", string.Join( "\n", block.Summary ), $"Replaced by RTC-11's approved copy in the {group.Name} group's Body" );
			for ( var i = 0; i < block.Cost.Length; i++ )
			{
				table.Moved( $"{key} Cost[{i}]", block.Cost[ i ], $"PriceItem in the {group.Name} group" );
			}
		}

		return groups;

		PriceGroup New( string name, int sort ) =>
			new() { Site = sites.Indoor, Name = name, Sort = sort };

		PriceGroup Service( string name, string code, string body, int sort ) =>
			new() { Site = sites.Indoor, Name = name, Code = code, Body = body, Sort = sort };
	}
}
