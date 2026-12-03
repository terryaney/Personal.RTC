namespace Rtc.Web.Configuration;

public static class PresentationSettings
{
	public const string MergeCookie = "Rtc.Presentation.Merge";
	public const string MembershipCookie = "Rtc.Presentation.FullMembership";

	public static bool MergeSupport( HttpContext context ) => Enabled( context, MergeCookie );
	public static bool FullMembership( HttpContext context ) => Enabled( context, MembershipCookie );

	private static bool Enabled( HttpContext context, string cookie ) =>
		context.User.IsInRole( nameof( StaffRole.Admin ) ) && context.Request.Cookies[ cookie ] == "1";
}
