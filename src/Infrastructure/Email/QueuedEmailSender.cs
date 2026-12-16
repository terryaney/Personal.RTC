using System.Threading.Channels;

namespace Rtc.Web.Infrastructure;

/// <summary>Queues each email and sends it after the request has answered, since SMTP takes a second or two per email.</summary>
public sealed class QueuedEmailSender( SmtpEmailSender smtp, IHttpContextAccessor http ) : BackgroundService, IEmailSender
{
	private sealed record Email( string To, string Subject, string Body, string? Bcc, string? Html, string? ToName );

	private readonly Channel<Email> queue = Channel.CreateUnbounded<Email>( new UnboundedChannelOptions { SingleReader = true } );

	public Task SendAsync( string to, string subject, string body, CancellationToken cancellationToken, string? bcc = null, string? html = null, string? toName = null )
	{
		// Links are written while the request is still here: the background send has no request to take the site's address from.
		var root = http.HttpContext?.Request is { } request ? $"{request.Scheme}://{request.Host}{request.PathBase}" : "";
		var email = new Email( to, subject, body.Replace( NotificationLetter.SiteRoot, root, StringComparison.Ordinal ), bcc, html?.Replace( NotificationLetter.SiteRoot, root, StringComparison.Ordinal ), toName );

		queue.Writer.TryWrite( email );
		return Task.CompletedTask;
	}

	protected override async Task ExecuteAsync( CancellationToken stoppingToken )
	{
		try
		{
			await foreach ( var email in queue.Reader.ReadAllAsync( stoppingToken ) ) await SendAsync( email, stoppingToken );
		}
		catch ( OperationCanceledException ) when ( stoppingToken.IsCancellationRequested )
		{
			while ( queue.Reader.TryRead( out var email ) ) await SendAsync( email, CancellationToken.None );
		}
	}

	private async Task SendAsync( Email email, CancellationToken cancellationToken )
	{
		try
		{
			await smtp.SendAsync( email.To, email.Subject, email.Body, cancellationToken, email.Bcc, email.Html, email.ToName );
		}
		// SmtpEmailSender has logged it; the rest of the queue still goes.
		catch ( Exception ) { }
	}
}
