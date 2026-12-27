namespace Rtc.Web.Pages.Admin;

/// <summary>The pages in each area's sub-nav, in order; each route's last segment is its title in kebab case.</summary>
public static class SiteSections
{
	public const string ProShopPage = "/Admin/ProShop/Index";

	public static readonly Section Reports = new( "/Admin/Reports/Index", Rtc.Web.Pages.Admin.Reports.IndexModel.Title, [], Icon: "admin-i-list" );

	/// <summary>Staff's own logged hours, at <c>/admin/employees</c>.</summary>
	public static readonly Section Employees = new( "/Admin/Employees/Index", Rtc.Web.Pages.Admin.Employees.IndexModel.Title, [], Icon: "admin-i-clock" );

	/// <summary>Accounting's reports on those hours, at <c>/admin/accounting</c>.</summary>
	public static readonly Section Accounting = new( "/Admin/Accounting/Index", Rtc.Web.Pages.Admin.Accounting.IndexModel.Title, [], Icon: "admin-i-list" );

	/// <param name="ChildTables">Tables whose rows the page lists and edits; their history shows in the page's history (<c>Photo</c>'s only cards titled for the page, since two site sections own photo lists).</param>
	/// <param name="Checklist">What the Seasonal Maintenance checklist says to update on the page; null keeps the page off the checklist.</param>
	/// <param name="Icon">The <c>_AdminIcons</c> symbol beside the section on its area's dashboard.</param>
	public sealed record Section( string Page, string Title, IReadOnlyList<string> ChildTables, string? Checklist = null, string Icon = "admin-i-text" )
	{
		/// <returns>True when <paramref name="page"/> is in this section's folder: the section page or one of its child pages.</returns>
		public bool Holds( string? page ) => page?.StartsWith( Page[ ..( Page.LastIndexOf( '/' ) + 1 ) ], StringComparison.Ordinal ) == true;

		/// <summary>The section's folder under <c>/Admin</c> ("BookingDetails").</summary>
		public string Folder => Page.Split( '/' )[ 2 ];
	}

	public static readonly IReadOnlyList<Section> All =
	[
		new( "/Admin/SiteDetails/Index", SiteDetails.IndexModel.Title, [ nameof( Rtc.Web.Data.Photo ) ], "Name, contact details and brochure", "admin-i-list" ),
		new( "/Admin/Programs/Index", Programs.IndexModel.Title, [ nameof( Rtc.Web.Data.SiteProgram ) ], "Programs start, registration dates, prices, levels, schedules and sessions", "admin-i-users" ),
		new( ProShopPage, ProShop.IndexModel.Title, [ nameof( Rtc.Web.Data.PriceGroup ), nameof( Rtc.Web.Data.PriceItem ), nameof( Rtc.Web.Data.Photo ) ], "Stringing, string and service prices", "admin-i-store" ),
		new( "/Admin/Seasons/Index", Seasons.IndexModel.Title, [ nameof( Rtc.Web.Data.SiteSeason ), nameof( Rtc.Web.Data.SiteException ) ], "Season dates, weekly hours and ball machines", "admin-i-clock" ),
		new( "/Admin/Membership/Index", Membership.IndexModel.Title, [ nameof( Rtc.Web.Data.MembershipDue ) ], "Dues, fees and the guest fee", "admin-i-address-book" ),
		new( "/Admin/BookingDetails/Index", BookingDetails.IndexModel.Title, [ nameof( Rtc.Web.Data.CourtRate ) ], "Booking window, ball machine fee and rates", "rtc-i-court" ),
		new( "/Admin/PctGroups/Index", PctGroups.IndexModel.Title, [ nameof( Rtc.Web.Data.PctGroup ) ], Icon: "admin-i-repeat" ),
		new( "/Admin/PageText/Index", PageText.IndexModel.Title, [ nameof( Rtc.Web.Data.PageText ) ] )
	];

	/// <summary>Pages in a checklist section's folder that always edit live, never a Seasonal Maintenance draft.</summary>
	public static readonly IReadOnlySet<string> LivePages = new HashSet<string> { Seasons.ScheduleExceptionModel.PageName };

	/// <summary>The club-wide pages, under <c>/admin/club/</c>.</summary>
	public static readonly IReadOnlyList<Section> Club =
	[
		new( "/Admin/WhatsNew/Index", WhatsNew.IndexModel.Title, [ nameof( Rtc.Web.Data.Update ) ], Icon: "admin-i-bullhorn" ),
		new( "/Admin/Events/Index", Events.IndexModel.Title, [ nameof( Rtc.Web.Data.Event ), nameof( Rtc.Web.Data.EventOccurrence ) ], Icon: "admin-i-trophy" ),
		new( "/Admin/Media/Index", Media.IndexModel.Title, [ nameof( Rtc.Web.Data.MediaFile ), nameof( Rtc.Web.Data.Document ) ], Icon: "admin-i-image" ),
		new( "/Admin/HomePage/Index", HomePage.IndexModel.Title, [ nameof( Rtc.Web.Data.Photo ) ], Icon: "admin-i-house" ),
		All.Single( s => s.Page == ProShopPage ),
		new( "/Admin/Pros/Index", Pros.IndexModel.Title, [ nameof( Rtc.Web.Data.Pro ) ], Icon: "admin-i-circle-user" ),
		new( "/Admin/Members/Index", Members.IndexModel.Title, [ nameof( Rtc.Web.Data.Member ) ], Icon: "admin-i-address-book" ),
		new( "/Admin/Notifications/Index", Notifications.IndexModel.Title, [ nameof( Rtc.Web.Data.Notification ) ], Icon: "admin-i-envelope" )
	];

	/// <summary>A site's sections for its checklist and draft: Page Text only when <see cref="PageBlocks"/> has blocks for it, and Pro Shop only for Indoor, titled for the RTC area that shows it.</summary>
	public static IEnumerable<Section> ForSite( string siteCode ) =>
		All.Where( s => ( s.Page != "/Admin/PageText/Index" || PageBlocks.ForSite( siteCode ).Any() ) && ( s.Page != ProShopPage || siteCode == AdminSite.Indoor ) )
			.Select( s => s.Page == ProShopPage ? s with { Title = $"{AdminSite.ClubShortName} › {s.Title}" } : s );

	/// <summary>The sub-nav for a site or the club.</summary>
	public static IEnumerable<Section> ForArea( string code ) => code == AdminSite.Club ? Club : ForSite( code ).Where( s => s.Page != ProShopPage );

	public static string RouteSite( Section section, string area ) => section.Page == ProShopPage && area == AdminSite.Club ? AdminSite.Indoor : area;

	public static string? AreaForPage( string? site, string? page ) =>
		site == AdminSite.Indoor && Find( ProShopPage )!.Holds( page ) ? AdminSite.Club : site;

	public static IEnumerable<Section> ForArea( string code, System.Security.Claims.ClaimsPrincipal user ) =>
		ForArea( code ).Where( s => s.Page.StartsWith( "/Admin/Members/", StringComparison.Ordinal ) ? user.MakesBookings()
			: user.EditsContent() );

	public static Section? Find( string? page ) => All.Concat( Club ).Append( Reports ).FirstOrDefault( s => s.Page == page );

	public static string? TitleOf( string? page ) => Find( page )?.Title;
}
