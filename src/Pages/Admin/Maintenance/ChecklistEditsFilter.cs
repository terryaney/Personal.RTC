using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Rtc.Web.Pages.Admin.History;

namespace Rtc.Web.Pages.Admin.Maintenance;

/// <summary>After a save on an unticked checklist section, asks at once for the section page's own Save, else remembers the section so leaving it asks.</summary>
public sealed class ChecklistEditsFilter : IAsyncPageFilter
{
	public const string AskNowKey = "ChecklistAskNow";

	public Task OnPageHandlerSelectionAsync( PageHandlerSelectedContext context ) => Task.CompletedTask;

	public async Task OnPageHandlerExecutionAsync( PageHandlerExecutingContext context, PageHandlerExecutionDelegate next )
	{
		var executed = await next();

		var http = context.HttpContext;
		if ( !HttpMethods.IsPost( http.Request.Method ) || executed.Exception is not null ) return;
		if ( context.HandlerInstance is not PageModel model || model.TempData.Peek( "Message" ) is not string message || message == ContentHistoryWriter.NothingChanged ) return;

		var site = AdminSite.FromRoute( http );
		if ( site is not ( AdminSite.Indoor or AdminSite.Outdoor ) ) return;

		var page = context.ActionDescriptor.ViewEnginePath == HistoryOwners.HistoryPage
			? http.GetEndpoint()?.Metadata.GetMetadata<HistoryOwner>()?.Page
			: context.ActionDescriptor.ViewEnginePath;
		if ( page is null || SiteSections.LivePages.Contains( page ) || Seasons.IndexModel.IsExceptionHistory( http, page ) ) return;
		if ( page == "/Admin/Seasons/Index" && context.HandlerMethod?.Name is { } handler && Seasons.IndexModel.LiveHandlers.Contains( handler ) ) return;

		var section = SiteSections.ForSite( site ).FirstOrDefault( s => s.Checklist is not null && s.Holds( page ) );
		if ( section is null ) return;

		var checklist = await MaintenanceChecklist.LoadAsync( http.RequestServices.GetRequiredService<RtcDbContext>(), site, section.Page );
		if ( checklist?.Current is not { Done: false } ) return;

		var edited = checklist.EditedFolders( http.Request );
		if ( page == section.Page && string.IsNullOrEmpty( context.HandlerMethod?.Name ) )
		{
			model.TempData[ AskNowKey ] = true;
			checklist.WriteEdited( http.Response, edited.Where( f => f != section.Folder ) );
		}
		else
		{
			checklist.WriteEdited( http.Response, [ .. edited, section.Folder ] );
		}
	}
}
