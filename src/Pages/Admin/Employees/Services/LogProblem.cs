namespace Rtc.Web.Pages.Admin.Employees;

/// <summary>One reason a save was refused; a refused save returns all of them.</summary>
/// <param name="Field">The editor's <c>data-field</c> to mark; null when it isn't about one field.</param>
public sealed record LogProblem( string? Field, string Message );