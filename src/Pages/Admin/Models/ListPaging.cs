namespace Rtc.Web.Pages.Admin;

public sealed record ListPaging( int Page, int Pages, string? PreviousUrl, string? NextUrl );
