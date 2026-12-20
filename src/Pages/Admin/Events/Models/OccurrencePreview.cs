using Rtc.Web.Pages.Events;

namespace Rtc.Web.Pages.Admin.Events;

public sealed record OccurrencePreview( OccurrencePreview.View Display, EventList.Dated Date, object Content, string DetailsText = "" )
{
	public enum View { Details, ComingUp, EarlierThisYear, ThisWeek, Tomorrow, Today, HavingABlast, HadABlast }

	public static readonly IReadOnlyList<SitePreview.Choice> Choices =
	[
		new( "Events", nameof( View.Details ), "Event Details" ),
		new( "Events", nameof( View.ComingUp ), "Coming Up" ),
		new( "Events", nameof( View.EarlierThisYear ), "Earlier This Year" ),
		new( "Home", nameof( View.ThisWeek ), "This Week at RTC" ),
		new( "Home", nameof( View.Tomorrow ), "Tomorrow" ),
		new( "Home", nameof( View.Today ), "Today" ),
		new( "Home", nameof( View.HavingABlast ), "We're Having a Blast!" ),
		new( "Home", nameof( View.HadABlast ), "We Had a Blast!" )
	];
}
