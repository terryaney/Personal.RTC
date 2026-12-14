namespace Rtc.Web.Infrastructure;

public interface IEmailSender
{
	/// <param name="bcc">Blind-copied address; null or blank for none.</param>
	Task SendAsync( string to, string subject, string body, CancellationToken cancellationToken, string? bcc = null );
}
