using Rtc.Import.Report;
using Rtc.Web.Data;

namespace Rtc.Import.Tables;

public sealed record SeededPriceGroups( PriceGroup StringingServices, PriceGroup Strings, PriceGroup PrivateLessons, PriceGroup Parties, PriceGroup BirthdayParties );

public static class PriceGroupSeed
{
	public static SeededPriceGroups Seed( SeededSites sites, SeededServices services, RtcDbContext db, ImportReport report )
	{
		var groups = new SeededPriceGroups(
			New( "Stringing Services", null, 1 ),
			New( "Strings", null, 2 ),
			New( services.Privates.Title, services.Privates, 3 ),
			New( services.Parties.Title, services.Parties, 4 ),
			New( services.Birthdays.Title, services.Birthdays, 5 ) );

		var table = report.Table( "PriceGroup", sourceRows: null, "Site", "Sort", "Name", "Service" );
		foreach ( var group in new[] { groups.StringingServices, groups.Strings, groups.PrivateLessons, groups.Parties, groups.BirthdayParties } )
		{
			db.PriceGroups.Add( group );
			table.Row( "Indoor", group.Sort, group.Name, group.Service?.Code );
		}

		return groups;

		PriceGroup New( string name, Service? service, int sort ) =>
			new() { Site = sites.Indoor, Name = name, Service = service, Sort = sort };
	}
}
