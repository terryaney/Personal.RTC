using Rtc.Import.Report;
using Rtc.Web.Data;

namespace Rtc.Import.Tables;

public static class EventSeriesSeed
{
	public static IReadOnlyDictionary<string, EventSeries> Seed( RtcDbContext db, ImportReport report )
	{
		var table = report.Table( "EventSeries", sourceRows: null, "Name" );
		var series = new Dictionary<string, EventSeries>();

		foreach ( var name in EventImport.ApprovedSeriesNames )
		{
			var row = new EventSeries { Name = name };
			db.EventSeries.Add( row );
			series.Add( name, row );
			table.Row( name );
		}

		return series;
	}
}
