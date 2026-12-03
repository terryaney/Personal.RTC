using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Admin.History;

/// <summary>The crumbs History shows between the section and "Edit History", ending with the owner page; null when the row isn't found.</summary>
/// <param name="values">History's route values: the owner page's own (site, id, groupId).</param>
/// <param name="ownerUrl">The owner page's URL: History's URL without <c>/history</c>.</param>
public delegate Task<IReadOnlyList<Crumb>?> HistoryCrumbs( RtcDbContext db, IUrlHelper url, RouteValueDictionary values, string ownerUrl );

/// <summary>A page with View History; its history's URL is the page's own URL plus <c>/history</c>.</summary>
/// <param name="Table">The table the page edits, by row id when the route has an <c>id</c>; <c>Site</c> for a site section page.</param>
/// <param name="Crumbs">Null for a section page, whose crumb the layout adds.</param>
public sealed record HistoryOwner( string Page, string Table, HistoryCrumbs? Crumbs = null );

public static class HistoryOwners
{
	public const string HistoryPage = "/Admin/History/Index";
	public const string Segment = "history";

	public static readonly IReadOnlyList<HistoryOwner> All =
	[
		new( "/Admin/SiteDetails/Index", nameof( Site ) ),
		new( "/Admin/BookingDetails/Index", nameof( Site ) ),
		new( "/Admin/PageText/Index", nameof( Site ) ),
		new( "/Admin/Membership/Index", nameof( Site ) ),
		new( "/Admin/ProShop/Index", nameof( Site ) ),
		new( "/Admin/PctGroups/Index", nameof( Site ) ),
		new( "/Admin/PctGroups/Group", nameof( PctGroup ), async ( db, url, values, ownerUrl ) =>
		{
			var id = Id( values, "id" );
			var name = await db.PctGroups.Where( g => g.Id == id ).Select( g => g.Name ).SingleOrDefaultAsync();
			return name is null ? null : [ new( name, ownerUrl ) ];
		} ),
		new( Seasons.ScheduleExceptionModel.PageName, nameof( SiteException ), async ( db, url, values, ownerUrl ) =>
		{
			var id = Id( values, "id" );
			var exception = await db.SiteExceptions.AsNoTracking().SingleOrDefaultAsync( e => e.Id == id );
			return exception is null ? null : [ new( Seasons.ScheduleExceptionModel.CrumbFor( exception ), ownerUrl ) ];
		} ),
		new( "/Admin/Seasons/Index", nameof( Site ) ),
		new( "/Admin/Seasons/Season", nameof( SiteSeason ), async ( db, url, values, ownerUrl ) =>
		{
			var id = Id( values, "id" );
			var name = await db.SiteSeasons.Where( s => s.Id == id ).Select( s => s.Name ).SingleOrDefaultAsync();
			return name is null ? null : [ new( name, ownerUrl ) ];
		} ),
		new( "/Admin/Programs/Index", nameof( Site ) ),
		new( "/Admin/Programs/Program", nameof( SiteProgram ), ProgramCrumbs ),
		new( "/Admin/Programs/Levels", nameof( SiteProgram ), ProgramCrumbs ),
		new( "/Admin/Programs/Schedules", nameof( SiteProgram ), ProgramCrumbs ),
		new( "/Admin/Programs/Hours", nameof( SiteProgram ), ProgramCrumbs ),
		new( "/Admin/HomePage/Index", nameof( Photo ) ),
		new( "/Admin/WhatsNew/Index", nameof( Update ) ),
		new( "/Admin/Events/Index", nameof( Event ) ),
		new( "/Admin/Pros/Index", nameof( Pro ) ),
		new( "/Admin/Pros/Pro", nameof( Pro ), async ( db, url, values, ownerUrl ) =>
		{
			var id = Id( values, "id" );
			var name = await db.Pros.Where( p => p.Id == id ).Select( p => p.Name ).SingleOrDefaultAsync();
			return name is null ? null : [ new( name, ownerUrl ) ];
		} ),
		new( "/Admin/Media/Index", nameof( MediaFile ) ),
		new( "/Admin/Media/Image", nameof( MediaFile ), async ( db, url, values, ownerUrl ) =>
		{
			var id = Id( values, "id" );
			var image = await db.MediaFiles.AsNoTracking().Include( m => m.Folder ).Include( m => m.EventOccurrence ).ThenInclude( o => o!.Event ).SingleOrDefaultAsync( m => m.Id == id );
			return image is null ? null : [ Media.ImageModel.Parent( url, image ), new( image.FileName, ownerUrl ) ];
		} ),
		new( "/Admin/Media/Document", nameof( Document ), async ( db, url, values, ownerUrl ) =>
		{
			var id = Id( values, "id" );
			var title = await db.Documents.Where( d => d.Id == id ).Select( d => d.Title ).SingleOrDefaultAsync();
			return title is null ? null :
			[
				new( Media.DocumentModel.DocumentsCrumb, url.Page( "/Admin/Media/Index", new { site = AdminSite.Club, show = Media.IndexModel.DocumentsShow } ) ),
				new( title, ownerUrl )
			];
		} ),
		new( "/Admin/BookingDetails/Rate", nameof( CourtRate ), async ( db, url, values, ownerUrl ) =>
		{
			var id = Id( values, "id" );
			var name = await db.CourtRates.Where( r => r.Id == id ).Select( r => r.Name ).SingleOrDefaultAsync();
			return name is null ? null : [ new( name, ownerUrl ) ];
		} ),
		new( "/Admin/Membership/Due", nameof( MembershipDue ), async ( db, url, values, ownerUrl ) =>
		{
			var id = Id( values, "id" );
			var label = await db.MembershipDues.Where( d => d.Id == id ).Select( d => d.Label ).SingleOrDefaultAsync();
			return label is null ? null : [ new( label, ownerUrl ) ];
		} ),
		new( "/Admin/WhatsNew/Item", nameof( Update ), async ( db, url, values, ownerUrl ) =>
		{
			var id = Id( values, "id" );
			var title = await db.Updates.Where( u => u.Id == id ).Select( u => u.Title ).SingleOrDefaultAsync();
			return title is null ? null : [ new( title, ownerUrl ) ];
		} ),
		new( "/Admin/WhatsNew/Event", nameof( Update ), async ( db, url, values, ownerUrl ) =>
		{
			var id = Id( values, "id" );
			var title = await db.Updates.Where( u => u.Id == id && u.EventOccurrence != null ).Select( u => u.EventOccurrence!.Event.Title ).SingleOrDefaultAsync();
			return title is null ? null : [ new( title, ownerUrl ) ];
		} ),
		new( "/Admin/Events/Item", nameof( Event ), async ( db, url, values, ownerUrl ) =>
		{
			var id = Id( values, "id" );
			var title = await db.Events.Where( e => e.Id == id ).Select( e => e.Title ).SingleOrDefaultAsync();
			return title is null ? null : [ new( title, ownerUrl ) ];
		} ),
		new( "/Admin/Events/Occurrence", nameof( EventOccurrence ), async ( db, url, values, ownerUrl ) =>
		{
			var eventId = Id( values, "eventId" );
			var id = Id( values, "id" );
			var occurrence = await db.EventOccurrences.AsNoTracking().Include( o => o.Event ).SingleOrDefaultAsync( o => o.Id == id && o.EventId == eventId );
			if ( occurrence is null ) return null;

			return
			[
				new( occurrence.Event.Title, url.Page( "/Admin/Events/Item", new { site = AdminSite.Club, id = eventId } ) ),
				new( occurrence.FirstDate is { } first ? $"{first.Year}" : Events.OccurrenceModel.EditHeading, ownerUrl )
			];
		} ),
		new( Events.GalleryModel.PageName, nameof( MediaFile ), async ( db, url, values, ownerUrl ) =>
		{
			var eventId = Id( values, "eventId" );
			var id = Id( values, "id" );
			var occurrence = await db.EventOccurrences.AsNoTracking().Include( o => o.Event ).SingleOrDefaultAsync( o => o.Id == id && o.EventId == eventId );
			return occurrence is null ? null : Events.GalleryModel.Crumbs( url, occurrence, new( Events.GalleryModel.Title, ownerUrl ) );
		} ),
		new( "/Admin/PageText/Block", nameof( Data.PageText ), async ( db, url, values, ownerUrl ) =>
		{
			var id = Id( values, "id" );
			var text = await db.PageTexts.AsNoTracking().SingleOrDefaultAsync( t => t.Id == id );
			return text is not null && PageBlocks.Find( text.Page, text.BlockKey ) is { } block ? [ new( PageText.BlockModel.HeadingFor( block ), ownerUrl ) ] : null;
		} ),
		new( "/Admin/ProShop/Group", nameof( PriceGroup ), async ( db, url, values, ownerUrl ) =>
		{
			var id = Id( values, "id" );
			var name = await db.PriceGroups.Where( g => g.Id == id ).Select( g => g.Name ).SingleOrDefaultAsync();
			return name is null ? null : [ new( ProShop.GroupModel.HeadingFor( name ), ownerUrl ) ];
		} ),
		new( "/Admin/ProShop/Item", nameof( PriceItem ), async ( db, url, values, ownerUrl ) =>
		{
			var groupId = Id( values, "groupId" );
			var id = Id( values, "id" );
			var name = await db.PriceGroups.Where( g => g.Id == groupId ).Select( g => g.Name ).SingleOrDefaultAsync();
			var label = await db.PriceItems.Where( i => i.Id == id && i.PriceGroupId == groupId ).Select( i => i.Label ).SingleOrDefaultAsync();
			return name is null || label is null ? null :
			[
				new( ProShop.GroupModel.HeadingFor( name ), url.Page( "/Admin/ProShop/Group", new { site = values[ AdminSite.RouteKey ], id = groupId } ) ),
				new( label, ownerUrl )
			];
		} )
	];

	/// <summary>Every step of the program editor shows the program's whole history.</summary>
	private static async Task<IReadOnlyList<Crumb>?> ProgramCrumbs( RtcDbContext db, IUrlHelper url, RouteValueDictionary values, string ownerUrl )
	{
		var id = Id( values, "id" );
		var name = await db.SitePrograms.Where( p => p.Id == id ).Select( p => p.Name ).SingleOrDefaultAsync();
		return name is null ? null : [ new( name, ownerUrl ) ];
	}

	/// <returns>The current page's history URL.</returns>
	public static string? HistoryUrl( this IUrlHelper url ) => url.Page( null ) is { } page ? $"{page}/{Segment}" : null;

	/// <returns>The route's int value <paramref name="key"/>; History's routes constrain it to an int.</returns>
	public static int Id( RouteValueDictionary values, string key ) => Convert.ToInt32( values[ key ], System.Globalization.CultureInfo.InvariantCulture );

	/// <summary>Gives History one route per owner page: the page's route plus <c>/history</c>, with its id required.</summary>
	public sealed class RouteProvider : IPageRouteModelProvider
	{
		// Runs after the compiled page provider (-1000), which creates the route models read here.
		public int Order => 0;

		public void OnProvidersExecuting( PageRouteModelProviderContext context )
		{
			var history = context.RouteModels.Single( m => m.ViewEnginePath == HistoryPage );
			history.Selectors.Clear();

			foreach ( var owner in All )
			{
				var template = context.RouteModels.Single( m => m.ViewEnginePath == owner.Page ).Selectors.Single().AttributeRouteModel!.Template!;
				history.Selectors.Add( new SelectorModel
				{
					AttributeRouteModel = new AttributeRouteModel { Template = $"{template.Replace( "?}", "}" )}/{Segment}" },
					EndpointMetadata = { owner }
				} );
			}
		}

		public void OnProvidersExecuted( PageRouteModelProviderContext context ) { }
	}
}
