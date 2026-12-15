using Rtc.Import.Report;

namespace Rtc.Import.Tables;

/// <summary>Big Cat's Group, an Indoor drop-in program the source doesn't have (Terry, 2026-12-14).</summary>
public static class BigCatsGroupSeed
{
	public const string Name = "Big Cat's Group";

	public static void Seed( SeededSites sites, RtcDbContext db, ImportReport report )
	{
		var table = report.Table( "SiteProgram (added)", sourceRows: null, "Site", "Name", "Price", "Membership", "Maximum Drop-Ins", "Hours" );
		var site = sites.Indoor;
		var season = db.SiteSeasons.Local.Single( s => s.Site == site && s.Name == "Sept-May" );
		var row = new SiteProgram
		{
			Site = site,
			Group = ProgramGroup.Adult,
			Slug = "big-cats-group",
			Name = Name,
			Lede = "Legendary Sunday battles that have been waged for decades!",
			PriceCents = 1500,
			PriceUnit = "Visit",
			Membership = ProgramMembership.NotRequired,
			RecordDropInNames = true,
			MaxDropIns = 12,
			Sort = db.SitePrograms.Local.Count( p => p.Site == site && p.Group == ProgramGroup.Adult ) + 1,
			Active = true,
			Levels = [ new ProgramLevel { Key = "time", Name = Name } ],
			Schedules =
			[
				new ProgramSchedule
				{
					Name = "Default Schedule",
					Sessions = [ new ProgramSession { Name = "All Season", Ranges = [ new DateRange { First = season.FirstDate, Last = season.LastDate } ] } ],
					Hours = [ new HoursRow { Days = [ DayOfWeek.Sunday ], Cells = [ new HoursCell { LevelKey = "time", Times = [ new TimeRange { Start = new( 14, 30 ), End = new( 16, 0 ) } ] } ] } ]
				}
			]
		};
		row.Rekey();
		db.SitePrograms.Add( row );
		table.Row( "Indoor", row.Name, "$15 per Visit", row.Membership.ToString(), row.MaxDropIns, $"Sunday 2:30-4:00pm, {season.FirstDate:yyyy-MM-dd} to {season.LastDate:yyyy-MM-dd}" );
	}
}
