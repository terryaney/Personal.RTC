namespace Rtc.Web.Data;

public class MediaFolder
{
	public const string IndoorCode = "indoor";
	public const string OutdoorCode = "outdoor";
	public const string ProsCode = "pros";
	public const string ProShopCode = "pro-shop";
	public const string FlyersCode = "flyers";
	public const string ShoutOutsCode = "shout-outs";
	public const string MiscCode = "misc";

	public int Id { get; set; }
	/// <summary>The folder's directory under <c>media/</c>.</summary>
	public required string Code { get; set; }
	public required string Name { get; set; }
	public int Sort { get; set; }
}
