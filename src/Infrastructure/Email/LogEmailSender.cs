using System.Diagnostics;

namespace Rtc.Web.Infrastructure;

public sealed partial class LogEmailSender( ILogger<LogEmailSender> logger, IHostEnvironment environment ) : IEmailSender
{
	public Task SendAsync( string to, string subject, string body, CancellationToken cancellationToken, string? bcc = null, string? html = null, string? toName = null )
	{
		LogEmailNotSent( to, bcc ?? "" );

		// The body holds sign-in codes, so it reaches the log only on a developer's machine.
		if ( environment.IsDevelopment() )
		{
			LogEmailBody( to, subject, body );
		}

		if ( Debugger.IsAttached )
		{
			Debugger.Log( 0, null, $"Email to {to}: {subject}\n{body}\n" );
		}

		return Task.CompletedTask;
	}

	[LoggerMessage( Level = LogLevel.Warning, Message = "Email not sent (no provider yet) to {to}, bcc {bcc}" )]
	private partial void LogEmailNotSent( string to, string bcc );

	[LoggerMessage( Level = LogLevel.Debug, Message = "Development email to {to}: {subject}\n{body}" )]
	private partial void LogEmailBody( string to, string subject, string body );
}
