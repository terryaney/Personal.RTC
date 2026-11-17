using Rtc.Import.Report;
using Rtc.Import.Source;
using Rtc.Web.Data;

namespace Rtc.Import.Tables;

public sealed record SeededServices( Service Privates, Service Parties, Service Birthdays );

public static class ServiceImport
{
	private const string PrivatesTitle = "Private Lessons";
	private const string PartiesTitle = "Parties";
	private const string BirthdaysTitle = "Birthday Parties";

	private const string PrivatesBody =
		"""
		Book a private lesson, or a semi-private lesson for two, with any of our teaching pros. It's the quickest way to sharpen your technique and strategy, or to find the extra edge you've been looking for. Lessons are open to juniors and adults, for 30 minutes or a full hour.
		""";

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

	public static SeededServices Import( RtcSettings source, SeededSites sites, RtcDbContext db, ImportReport report )
	{
		var services = new[]
		{
			( Key: "Privates", Code: "privates", Title: PrivatesTitle, Source: source.Privates, Body: PrivatesBody ),
			( Key: "Parties", Code: "parties", Title: PartiesTitle, Source: source.Parties, Body: PartiesBody ),
			( Key: "Birthdays", Code: "birthdays", Title: BirthdaysTitle, Source: source.Birthdays, Body: BirthdaysBody )
		};

		var table = report.Table( "Service", sourceRows: services.Length, "Site", "Sort", "Code", "Title", "Body" );

		var imported = new List<Service>();
		foreach ( var service in services )
		{
			var row = new Service { Site = sites.Indoor, Code = service.Code, Title = service.Title, Body = service.Body, Sort = imported.Count + 1, Active = true };
			db.Services.Add( row );
			imported.Add( row );
			table.Row( "Indoor", row.Sort, row.Code, row.Title, row.Body );

			table.Moved( $"{service.Key} Summary", string.Join( "\n", service.Source.Summary ), "Replaced by approved copy (RTC-07, 2026-11-16)" );
			for ( var i = 0; i < service.Source.Cost.Length; i++ )
			{
				table.Moved( $"{service.Key} Cost[{i}]", service.Source.Cost[ i ], $"PriceItem in the PriceGroup of service \"{service.Code}\"" );
			}
		}

		return new SeededServices( imported[ 0 ], imported[ 1 ], imported[ 2 ] );
	}
}
