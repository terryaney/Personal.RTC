using Rtc.Import.Report;
using Rtc.Import.Source;

namespace Rtc.Import.Tables;

public sealed record SeededServices( Service Privates, Service Parties, Service Birthdays );

public static class ServiceImport
{
	private const string PrivatesTitle = "Private Lessons";
	private const string PartiesTitle = "Parties";
	private const string BirthdaysTitle = "Birthday Parties";

	public static SeededServices Import( RtcSettings source, SeededSites sites, RtcDbContext db, ImportReport report )
	{
		var services = new[]
		{
			( Key: "Privates", Code: "privates", Title: PrivatesTitle, Source: source.Privates ),
			( Key: "Parties", Code: "parties", Title: PartiesTitle, Source: source.Parties ),
			( Key: "Birthdays", Code: "birthdays", Title: BirthdaysTitle, Source: source.Birthdays )
		};

		var table = report.Table( "Service", sourceRows: services.Length, "Site", "Sort", "Code", "Title" );

		var imported = new List<Service>();
		foreach ( var service in services )
		{
			var row = new Service { Site = sites.Indoor, Code = service.Code, Title = service.Title, Sort = imported.Count + 1, Active = true };
			db.Services.Add( row );
			imported.Add( row );
			table.Row( "Indoor", row.Sort, row.Code, row.Title );

			table.Moved( $"{service.Key} Summary", string.Join( "\n", service.Source.Summary ), "Approved copy goes in the service's public page code (RTC-11, 2026-11-19)" );
			for ( var i = 0; i < service.Source.Cost.Length; i++ )
			{
				table.Moved( $"{service.Key} Cost[{i}]", service.Source.Cost[ i ], $"PriceItem in the PriceGroup of service \"{service.Code}\"" );
			}
		}

		return new SeededServices( imported[ 0 ], imported[ 1 ], imported[ 2 ] );
	}
}
