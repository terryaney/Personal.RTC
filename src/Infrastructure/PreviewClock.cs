using System.Diagnostics;
using System.Globalization;

namespace Rtc.Web.Infrastructure;

/// <summary>The site's clock: real time, except that signed-in content staff, or anyone while a debugger is attached, may view a public page as of <c>?date=yyyy-MM-dd</c> and <c>?at=HH:mm</c> (club time).</summary>
public sealed class PreviewClock( IHttpContextAccessor accessor ) : TimeProvider
{
	public override DateTimeOffset GetUtcNow() =>
		PreviewAt( accessor.HttpContext ) is { } at ? ClubTime.ToUtc( at ) : System.GetUtcNow();

	/// <returns>The club time a request previews; null when it isn't a preview.</returns>
	public static DateTime? PreviewAt( HttpContext? context )
	{
		if ( context is null ) return null;

		var request = context.Request;
		var query = request.Query;

		// Courts has its own ?date= (the day picked) and the display its own preview; staff pages but the dashboard, and posts, always use the real time.
		// Sign-in reads the clock before User is set, so this can't be cached per request.
		var dashboard = request.Path.Equals( "/admin", StringComparison.OrdinalIgnoreCase ) || request.Path.Equals( "/admin/", StringComparison.OrdinalIgnoreCase );
		if ( !HttpMethods.IsGet( request.Method ) || !( query.ContainsKey( "date" ) || query.ContainsKey( "at" ) )
			|| request.Path.StartsWithSegments( "/admin" ) && !dashboard || request.Path.StartsWithSegments( "/courts" )
			|| !context.User.EditsContent() && !Debugger.IsAttached ) return null;

		var now = ClubTime.Now( System );
		var day = DateOnly.TryParseExact( query[ "date" ], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var picked ) ? picked : DateOnly.FromDateTime( now );
		var clock = TimeOnly.TryParseExact( query[ "at" ], [ "H:mm", "HH:mm" ], CultureInfo.InvariantCulture, DateTimeStyles.None, out var shown ) ? shown : TimeOnly.FromDateTime( now );
		return day.ToDateTime( clock );
	}
}
