namespace Rtc.Web.Pages.Admin;

/// <summary>The area an admin page works on: the <c>{site}</c> route value, a site or the club.</summary>
public static class AdminSite
{
	public const string Indoor = "indoor";
	public const string Outdoor = "outdoor";
	public const string Club = "club";
	public const string ClubName = "Rochester Tennis Connection";
	public const string ClubShortName = "RTC";
	public const string RouteKey = "site";
	public const string ConstraintName = "adminsite";
	public const string ClubConstraintName = "adminclub";
	public const string AreaConstraintName = "adminarea";

	/// <summary>The route's area code, lower case; null on a page without one.</summary>
	public static string? FromRoute( HttpContext http ) => Normalize( http.GetRouteValue( RouteKey ) as string );

	private static string? Normalize( string? code ) =>
		string.Equals( code, Indoor, StringComparison.OrdinalIgnoreCase ) ? Indoor
		: string.Equals( code, Outdoor, StringComparison.OrdinalIgnoreCase ) ? Outdoor
		: string.Equals( code, Club, StringComparison.OrdinalIgnoreCase ) ? Club
		: null;

	/// <summary><c>{site:adminsite}</c>: indoor or outdoor.</summary>
	public sealed class RouteConstraint : IRouteConstraint
	{
		public bool Match( HttpContext? httpContext, IRouter? route, string routeKey, RouteValueDictionary values, RouteDirection routeDirection ) =>
			Normalize( values[ routeKey ] as string ) is Indoor or Outdoor;
	}

	/// <summary><c>{site:adminclub}</c>: club only, for club-wide pages.</summary>
	public sealed class ClubConstraint : IRouteConstraint
	{
		public bool Match( HttpContext? httpContext, IRouter? route, string routeKey, RouteValueDictionary values, RouteDirection routeDirection ) =>
			Normalize( values[ routeKey ] as string ) is Club;
	}

	/// <summary><c>{site:adminarea}</c>: a site or the club.</summary>
	public sealed class AreaConstraint : IRouteConstraint
	{
		public bool Match( HttpContext? httpContext, IRouter? route, string routeKey, RouteValueDictionary values, RouteDirection routeDirection ) =>
			Normalize( values[ routeKey ] as string ) is not null;
	}
}
