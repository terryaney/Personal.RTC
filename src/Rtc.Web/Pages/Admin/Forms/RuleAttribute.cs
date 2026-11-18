namespace Rtc.Web.Pages.Admin.Forms;

/// <summary>The one message a field shows for any problem with it (blank, wrong format, out of range), stating what a valid value is.</summary>
[AttributeUsage( AttributeTargets.Property )]
public sealed class RuleAttribute( string message ) : Attribute
{
	public string Message { get; } = message;
}
