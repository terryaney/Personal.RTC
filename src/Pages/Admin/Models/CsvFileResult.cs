using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Admin;

public sealed class CsvFileResult<T>( IAsyncEnumerable<T> rows, string fileName, IReadOnlyList<string> columns, Func<T, IEnumerable<string?>> cells ) : IActionResult
{
	public CsvFileResult( IQueryable<T> rows, string fileName, IReadOnlyList<string> columns, Func<T, IEnumerable<string?>> cells )
		: this( rows.AsAsyncEnumerable(), fileName, columns, cells ) { }

	public async Task ExecuteResultAsync( ActionContext context )
	{
		var response = context.HttpContext.Response;
		response.ContentType = "text/csv; charset=utf-8";
		response.Headers.ContentDisposition = $"attachment; filename=\"{fileName}\"";
		response.Headers.CacheControl = "no-store";
		await using var writer = new StreamWriter( response.Body, new UTF8Encoding( true ), leaveOpen: true );
		await writer.WriteLineAsync( string.Join( ",", columns.Select( Cell ) ) );
		await foreach ( var row in rows.WithCancellation( context.HttpContext.RequestAborted ) )
		{
			await writer.WriteLineAsync( string.Join( ",", cells( row ).Select( Cell ) ) );
		}
	}

	private static string Cell( string? value )
	{
		value ??= "";
		var start = value.TrimStart();
		if ( start.Length > 0 && "=+-@".Contains( start[ 0 ] ) || value.IndexOfAny( ['\t', '\r', '\n'] ) >= 0 ) value = "'" + value;
		return "\"" + value.Replace( "\"", "\"\"" ) + "\"";
	}
}
