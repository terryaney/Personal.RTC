namespace Rtc.Web.Infrastructure.Email;

public sealed partial class LogEmailSender( ILogger<LogEmailSender> logger ) : IEmailSender
{
	public Task SendAsync( string to, string subject, string body, CancellationToken cancellationToken )
	{
		LogEmailNotSent( to, subject, body );
		return Task.CompletedTask;
	}

	[LoggerMessage( Level = LogLevel.Debug, Message = "Email not sent (no provider yet) to {to}: {subject}\n{body}" )]
	private partial void LogEmailNotSent( string to, string subject, string body );
}
