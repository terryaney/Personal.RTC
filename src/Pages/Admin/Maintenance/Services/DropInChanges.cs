using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Admin.Maintenance;

/// <summary>Drop-in programs whose draft changes the price, limit or drop-in recording that classes already booked from today on read live after Apply.</summary>
public static class DropInChanges
{
	/// <param name="Changes">Each change as staff read it, e.g. "Price per Visit $12 to $15".</param>
	public sealed record Warning( string Name, int Classes, IReadOnlyList<string> Changes );

	public static async Task<IReadOnlyList<Warning>> FindAsync( RtcDbContext live, RtcDbContext draft, string siteCode, DateOnly today )
	{
		var siteId = await live.Sites.AsNoTracking().Where( s => s.Code == siteCode ).Select( s => s.Id ).SingleAsync();
		var drafted = await draft.SitePrograms.AsNoTracking()
			.Where( p => p.SiteId == siteId && !p.IsDeleted )
			.Select( p => new { p.Id, p.Name, p.RecordDropInNames, p.PriceCents, p.PublicPriceCents, p.MaxDropIns } )
			.ToDictionaryAsync( p => p.Id );
		var current = await live.SitePrograms.AsNoTracking()
			.Where( p => p.SiteId == siteId && !p.IsDeleted )
			.Select( p => new { p.Id, p.Name, p.RecordDropInNames, p.PriceCents, p.PublicPriceCents, p.MaxDropIns } )
			.ToListAsync();

		var changed = new List<( int Id, string Name, List<string> Changes )>();
		foreach ( var now in current )
		{
			if ( !drafted.TryGetValue( now.Id, out var next ) || !now.RecordDropInNames && !next.RecordDropInNames ) continue;

			var changes = new List<string>();
			if ( now.RecordDropInNames != next.RecordDropInNames )
			{
				changes.Add( next.RecordDropInNames ? "starts recording drop-in names" : "stops recording drop-in names, so its classes no longer show as drop-ins" );
			}
			if ( next.RecordDropInNames )
			{
				if ( now.PriceCents != next.PriceCents ) changes.Add( $"Price per Visit {Money( now.PriceCents )} to {Money( next.PriceCents )}" );
				if ( now.PublicPriceCents != next.PublicPriceCents ) changes.Add( $"Public Price {Money( now.PublicPriceCents )} to {Money( next.PublicPriceCents )}" );
				if ( now.MaxDropIns != next.MaxDropIns ) changes.Add( $"Max Drop Ins {now.MaxDropIns?.ToString() ?? "no limit"} to {next.MaxDropIns?.ToString() ?? "no limit"}" );
			}

			if ( changes.Count > 0 ) changed.Add( ( now.Id, next.Name, changes ) );
		}

		if ( changed.Count == 0 ) return [];

		var ids = changed.Select( c => c.Id ).ToList();
		var classes = await live.Bookings.AsNoTracking()
			.Where( b => b.SiteId == siteId && b.Type == BookingType.Program && b.SiteProgramId != null && ids.Contains( b.SiteProgramId.Value ) && b.Date >= today )
			.GroupBy( b => b.SiteProgramId!.Value )
			.Select( g => new { Id = g.Key, Count = g.Count() } )
			.ToDictionaryAsync( g => g.Id, g => g.Count );

		return
		[
			.. changed
				.Where( c => classes.ContainsKey( c.Id ) )
				.Select( c => new Warning( c.Name, classes[ c.Id ], c.Changes ) )
				.OrderBy( p => p.Name, StringComparer.OrdinalIgnoreCase )
		];
	}

	private static string Money( int? cents ) => cents is { } c ? ProgramCost.Money( c ) : "none";
}
