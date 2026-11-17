using Rtc.Import.Report;
using Rtc.Web.Data;

namespace Rtc.Import.Tables;

public static class ProgramFamilySeed
{
	/// <returns>The seeded families by code.</returns>
	public static IReadOnlyDictionary<string, ProgramFamily> Seed( RtcDbContext db, ImportReport report )
	{
		var table = report.Table( "ProgramFamily", sourceRows: null, "Sort", "Code", "Group" );
		var families = new Dictionary<string, ProgramFamily>();

		foreach ( var ( code, group ) in SiteProgramImport.ApprovedFamilies )
		{
			var row = new ProgramFamily { Code = code, Group = group, Sort = families.Count + 1 };
			db.ProgramFamilies.Add( row );
			families.Add( code, row );
			table.Row( row.Sort, row.Code, row.Group );
		}

		return families;
	}
}
