namespace Rtc.Web.Infrastructure;

public interface IEmailSender
{
	Task SendAsync( string to, string subject, string body, CancellationToken cancellationToken );
}
