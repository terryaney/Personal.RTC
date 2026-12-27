namespace Rtc.Web.Pages.Admin.Employees;

/// <param name="Staff">The grid has a Staff column: accounting's reports.</param>
/// <param name="Strings">The Pro Shop's strings; null for a log without them.</param>
public sealed record LogEditor( DateOnly Today, bool Staff = false, IReadOnlyList<string>? Strings = null );
