using System.Diagnostics;

namespace Rtc.Web.Infrastructure.Email;

public sealed partial class LogEmailSender( ILogger<LogEmailSender> logger ) : IEmailSender
{
	public Task SendAsync( string to, string subject, string body, CancellationToken cancellationToken )
	{
		LogEmailNotSent( to );

		if ( Debugger.IsAttached )
		{
			Debugger.Log( 0, null, $"Email to {to}: {subject}\n{body}\n" );
		}

		return Task.CompletedTask;
	}

	[LoggerMessage( Level = LogLevel.Debug, Message = "Email not sent (no provider yet) to {to}" )]
	private partial void LogEmailNotSent( string to );
}
