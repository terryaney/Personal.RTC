namespace Rtc.Web.Infrastructure;

public interface IEmailSender
{
	/// <param name="bcc">Blind-copied address; null or blank for none.</param>
	/// <param name="html">HTML version of <paramref name="body"/>; null sends plain text only.</param>
	/// <param name="toName">Shown with <paramref name="to"/>; null for the address alone.</param>
	Task SendAsync( string to, string subject, string body, CancellationToken cancellationToken, string? bcc = null, string? html = null, string? toName = null );
}
