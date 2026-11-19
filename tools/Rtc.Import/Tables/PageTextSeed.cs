using Rtc.Import.Report;

namespace Rtc.Import.Tables;

/// <summary>One empty row per block in <see cref="PageBlocks"/> for each of its sites, so every block has an id to edit.</summary>
public static class PageTextSeed
{
	public static void Seed( SeededSites sites, RtcDbContext db, ImportReport report )
	{
		var table = report.Table( "PageText", sourceRows: null, "Site", "Page", "BlockKey" );
		var byCode = new Dictionary<string, Site> { [ sites.Indoor.Code ] = sites.Indoor, [ sites.Outdoor.Code ] = sites.Outdoor };

		foreach ( var block in PageBlocks.All )
		{
			foreach ( var code in block.SiteCodes )
			{
				db.PageTexts.Add( new PageText { Site = byCode[ code ], Page = block.Page, BlockKey = block.Key, Body = "" } );
				table.Row( byCode[ code ].Name, block.Page, block.Key );
			}
		}
	}
}
