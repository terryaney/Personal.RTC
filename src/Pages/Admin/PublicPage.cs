using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Admin;

/// <summary>The public page an admin page edits, which the admin footer's View Site Page opens; null where there is none or it isn't live.</summary>
public static class PublicPage
{
	/// <summary>ViewData key an admin page sets to its public page's app-relative path ("~/indoor").</summary>
	public const string ViewDataKey = "PublicPage";

	/// <returns>"~/" for the club area, else the site's page.</returns>
	public static string Area( string site ) => site == AdminSite.Club ? "~/" : $"~/{site}";

	/// <returns>The program's page while it's enabled and not deleted.</returns>
	public static string? Program( string site, SiteProgram? program ) =>
		program is { Active: true, IsDeleted: false } ? $"~/{site}/programs/{program.Slug}" : null;

	/// <returns>The pro's page while they're enabled, not deleted and have a Bio.</returns>
	public static string? Pro( Pro? pro ) => pro is { Active: true, IsDeleted: false } && !string.IsNullOrEmpty( pro.Bio ) ? $"~/pros/{pro.Slug}" : null;

	/// <summary>The public site's service pages read the Indoor Site's groups: built-in ones by code, the shop's from Pro Shop.</summary>
	/// <param name="groupCode">The group's built-in code; null for a shop group or the Pro Shop list.</param>
	public static string? ProShop( string site, string? groupCode ) =>
		site != AdminSite.Indoor ? null
		: groupCode switch
		{
			null => "~/pro-shop",
			PriceGroup.PrivatesCode => "~/lessons",
			PriceGroup.PartiesCode or PriceGroup.BirthdaysCode => "~/parties",
			_ => null
		};

	/// <param name="occurrenceId">The date being edited; null for the event, whose page shows its latest date.</param>
	/// <returns>The event's page for its latest date, else the date's year page; null when the event has no dated occurrence.</returns>
	public static async Task<string?> EventAsync( RtcDbContext db, int eventId, int? occurrenceId = null )
	{
		var linked = await db.Events.AsNoTracking().Where( e => e.Id == eventId && !e.IsDeleted ).Select( e => new { e.Slug } ).SingleOrDefaultAsync();
		if ( linked is null ) return null;

		var dates = await db.EventOccurrences.AsNoTracking()
			.Where( o => o.EventId == eventId && !o.IsDeleted && o.FirstDate != null )
			.Select( o => new { o.Id, First = o.FirstDate!.Value } )
			.ToListAsync();
		var latest = dates.OrderByDescending( d => d.First ).ThenByDescending( d => d.Id ).FirstOrDefault();
		if ( latest is null ) return null;

		if ( occurrenceId is null || occurrenceId == latest.Id ) return $"~/events/{linked.Slug}";

		return dates.SingleOrDefault( d => d.Id == occurrenceId ) is { } date ? $"~/events/{linked.Slug}/{date.First.Year}" : null;
	}
}
