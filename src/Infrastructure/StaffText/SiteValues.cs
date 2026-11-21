using Microsoft.AspNetCore.Html;
using Rtc.Web.Pages.Admin;

namespace Rtc.Web.Infrastructure;

/// <summary>
/// Data values for page code, by the names staff use in text (<c>indoor.site.guest-fee</c>).
/// A name without its site (<c>site.guest-fee</c>) reads <see cref="SiteCode"/>'s value.
/// </summary>
public sealed class SiteValues( RtcDbContext db, SiteValuesCache cache, IHttpContextAccessor http, IHostEnvironment environment, ILogger<SiteValues> logger )
{
	private string? siteCode;
	private SiteValuesCache.Snapshot? snapshot;

	/// <summary>The site a name without one reads: the route's <c>{site}</c> unless the page sets it.</summary>
	public string? SiteCode
	{
		get => siteCode ??= http.HttpContext is { } context && AdminSite.FromRoute( context ) is { } code && code != AdminSite.Club ? code : null;
		set => siteCode = value;
	}

	/// <returns>Exactly what the token shows: formatted, and empty when blank.</returns>
	public string Text( string name ) => Find( name, null )?.Text ?? "";

	/// <returns>Dollars; null when blank.</returns>
	public decimal? Money( string name ) => (decimal?)Find( name, DataValues.ValueKind.Money )?.Raw;

	/// <returns>The percent as a number (10 for 10%); null when blank.</returns>
	public decimal? Percent( string name ) => (decimal?)Find( name, DataValues.ValueKind.Percent )?.Raw;

	public DateOnly? Date( string name ) => (DateOnly?)Find( name, DataValues.ValueKind.Date )?.Raw;

	public int? Number( string name ) => (int?)Find( name, DataValues.ValueKind.Number )?.Raw;

	/// <summary>Renders staff-style markdown whose tokens may leave out the site, as the public page shows it.</summary>
	public IHtmlContent Render( string markdown )
	{
		var result = StaffText.Render( markdown, Snapshot.Texts( SiteCode ), preview: false, http.HttpContext?.Request.PathBase ?? "" );

		foreach ( var problem in result.Problems.Where( p => p.Blocks ) )
		{
			Fail( problem.Message );
		}

		return new HtmlString( result.Html );
	}

	private SiteValuesCache.Snapshot Snapshot => snapshot ??= cache.Get( db );

	private DataValues.Value? Find( string name, DataValues.ValueKind? kind )
	{
		var value = Snapshot.Find( name, SiteCode );

		if ( value is null )
		{
			Fail( $"Unknown data value: {name}" );
			return null;
		}

		if ( kind is not null && value.Kind != kind )
		{
			Fail( $"{name} is a {value.Kind} value, not {kind}." );
			return null;
		}

		return value;
	}

	private void Fail( string message )
	{
		if ( environment.IsDevelopment() ) throw new InvalidOperationException( message );

		logger.LogError( "{Message} ({Path})", message, http.HttpContext?.Request.Path.Value );
	}
}
