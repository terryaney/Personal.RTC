using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
using Microsoft.Extensions.Options;

namespace Rtc.Web.Infrastructure;

public sealed class SmtpOptions
{
	public const string SectionName = "MyKeep:RtcSecrets:Smtp";

	/// <summary>Host and port, as "smtp.example.com:587"; blank logs the email instead of sending it.</summary>
	public string Server { get; set; } = "";

	public bool IsSecure { get; set; }

	/// <summary>Also the From address.</summary>
	public string UserName { get; set; } = "";

	public string Password { get; set; } = "";
}

public sealed partial class SmtpEmailSender( IOptionsMonitor<SmtpOptions> options, IOptionsMonitor<RtcOptions> rtc, LogEmailSender fallback, IHostEnvironment environment, ILogger<SmtpEmailSender> logger ) : IEmailSender
{
	public async Task SendAsync( string to, string subject, string body, CancellationToken cancellationToken, string? bcc = null, string? html = null, string? toName = null )
	{
		var smtp = options.CurrentValue;
		if ( !string.IsNullOrWhiteSpace( rtc.CurrentValue.Email.RedirectAddress ) )
		{
			to = rtc.CurrentValue.Email.RedirectAddress.Trim();
			bcc = null;
		}

		if ( string.IsNullOrWhiteSpace( smtp.Server ) )
		{
			await fallback.SendAsync( to, subject, body, cancellationToken, bcc, html, toName );
			return;
		}

		// The body holds sign-in codes, so it reaches the log only on a developer's machine.
		if ( environment.IsDevelopment() )
		{
			LogEmailBody( to, subject, body );
		}

		if ( Debugger.IsAttached )
		{
			Debugger.Log( 0, null, $"Email to {toName} <{to}>: {subject}\n{body}\n" );
		}

		var colon = smtp.Server.LastIndexOf( ':' );
		var host = colon < 0 ? smtp.Server : smtp.Server[ ..colon ];
		var port = colon < 0 ? ( smtp.IsSecure ? 587 : 25 ) : int.Parse( smtp.Server[ ( colon + 1 ).. ], CultureInfo.InvariantCulture );

		using var client = new SmtpClient( host, port ) { EnableSsl = smtp.IsSecure };

		if ( !string.IsNullOrWhiteSpace( smtp.UserName ) )
		{
			client.Credentials = new NetworkCredential( smtp.UserName, smtp.Password );
		}

		try
		{
			using var message = new MailMessage( new MailAddress( smtp.UserName, EmailLetter.ClubName ), new MailAddress( to, toName ) )
			{
				Subject = subject,
				SubjectEncoding = Encoding.UTF8,
				Body = body,
				BodyEncoding = Encoding.UTF8
			};

			if ( html is not null )
			{
				message.AlternateViews.Add( AlternateView.CreateAlternateViewFromString( html, Encoding.UTF8, MediaTypeNames.Text.Html ) );
			}

			if ( !string.IsNullOrWhiteSpace( bcc ) )
			{
				message.Bcc.Add( bcc );
			}

			await client.SendMailAsync( message, cancellationToken );
			LogEmailSent( subject, to );
		}
		catch ( Exception ex )
		{
			logger.LogError( ex, "Email '{Subject}' to {To} not sent", subject, to );
			throw;
		}
	}

	[LoggerMessage( Level = LogLevel.Debug, Message = "Development email to {to}: {subject}\n{body}" )]
	private partial void LogEmailBody( string to, string subject, string body );

	[LoggerMessage( Level = LogLevel.Debug, Message = "Email '{subject}' sent to {to}" )]
	private partial void LogEmailSent( string subject, string to );
}
