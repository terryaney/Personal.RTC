namespace Rtc.Web.Pages.Admin;

/// <summary>The site a site-scoped admin page works on: the <c>{site:adminsite}</c> route value.</summary>
public static class AdminSite
{
	public const string Indoor = "indoor";
	public const string Outdoor = "outdoor";
	public const string RouteKey = "site";
	public const string ConstraintName = "adminsite";

	/// <summary>The route's site code, lower case; null on a page without one.</summary>
	public static string? FromRoute( HttpContext http ) => Normalize( http.GetRouteValue( RouteKey ) as string );

	private static string? Normalize( string? code ) =>
		string.Equals( code, Indoor, StringComparison.OrdinalIgnoreCase ) ? Indoor
		: string.Equals( code, Outdoor, StringComparison.OrdinalIgnoreCase ) ? Outdoor
		: null;

	public sealed class RouteConstraint : IRouteConstraint
	{
		public bool Match( HttpContext? httpContext, IRouter? route, string routeKey, RouteValueDictionary values, RouteDirection routeDirection ) =>
			Normalize( values[ routeKey ] as string ) is not null;
	}
}
