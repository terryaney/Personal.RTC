using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Courts;

namespace Rtc.Web.Infrastructure;

/// <summary>Sends booking emails from the database: releases due <see cref="EmailHold"/> rows into <see cref="OutboxEmail"/> rows, then sends each Pending one, so nothing is lost when the app restarts.</summary>
public sealed class EmailOutbox( IServiceScopeFactory scopes, SmtpEmailSender smtp, IHttpContextAccessor http, TimeProvider time, Microsoft.Extensions.Options.IOptionsMonitor<RtcOptions> options, ILogger<EmailOutbox> logger ) : BackgroundService
{
	public const int MaxAttempts = 2;

	public static readonly TimeSpan RetryAfter = TimeSpan.FromMinutes( 1 );

	public static readonly TimeSpan KeepFor = TimeSpan.FromDays( 60 );

	private static readonly TimeSpan poll = TimeSpan.FromSeconds( 15 );

	// A send still running after this is taken for dead (the process stopped mid-send), so the email is tried again.
	private static readonly TimeSpan lease = TimeSpan.FromMinutes( 5 );

	// IIS and the host stop waiting for the app a few seconds after shutdown starts.
	private static readonly TimeSpan shutdownBudget = TimeSpan.FromSeconds( 8 );

	private readonly SemaphoreSlim wake = new( 0, 1 );

	private DateTime purged;

	/// <returns>The request's site address, for the email's links; blank outside a request.</returns>
	public string Root() => http.HttpContext?.Request is { } request ? $"{request.Scheme}://{request.Host}{request.PathBase}" : "";

	/// <summary>Sends what's due now instead of at the next poll.</summary>
	public void Wake()
	{
		if ( wake.CurrentCount == 0 )
		{
			try { wake.Release(); }
			catch ( SemaphoreFullException ) { }
		}
	}

	protected override async Task ExecuteAsync( CancellationToken stoppingToken )
	{
		while ( !stoppingToken.IsCancellationRequested )
		{
			try
			{
				await RunAsync( false, stoppingToken );
				await wake.WaitAsync( poll, stoppingToken );
			}
			catch ( OperationCanceledException ) when ( stoppingToken.IsCancellationRequested ) { }
			catch ( Exception ex )
			{
				logger.LogError( ex, "Email outbox run failed" );
				try { await Task.Delay( poll, stoppingToken ); }
				catch ( OperationCanceledException ) { }
			}
		}

		// Held emails go now rather than wait for a next start that may be hours away; whatever doesn't send in time stays Pending.
		using var budget = new CancellationTokenSource( shutdownBudget );
		try
		{
			await RunAsync( true, budget.Token );
		}
		catch ( OperationCanceledException ) { }
		catch ( Exception ex )
		{
			logger.LogError( ex, "Email outbox shutdown run failed" );
		}
	}

	private async Task RunAsync( bool all, CancellationToken cancellationToken )
	{
		using var scope = scopes.CreateScope();
		var db = scope.ServiceProvider.GetRequiredService<RtcDbContext>();
		var now = ClubTime.Now( time );

		await BookingEmails.ReleaseAsync( db, options.CurrentValue, now, all );

		var due = await db.OutboxEmails.Where( e => e.Status == OutboxStatus.Pending && e.NextTry <= now ).OrderBy( e => e.Id ).Select( e => e.Id ).ToListAsync( cancellationToken );
		foreach ( var id in due ) await SendAsync( db, id, cancellationToken );

		if ( now - purged > TimeSpan.FromHours( 1 ) )
		{
			var before = now - KeepFor;
			await db.OutboxEmails.Where( e => e.Status != OutboxStatus.Pending && e.CreatedAt < before ).ExecuteDeleteAsync( cancellationToken );
			purged = now;
		}
	}

	private async Task SendAsync( RtcDbContext db, int id, CancellationToken cancellationToken )
	{
		var now = ClubTime.Now( time );

		// Claimed first, so another process running at the same time (an app pool recycle overlaps the old and new) skips it.
		var claimed = await db.OutboxEmails
			.Where( e => e.Id == id && e.Status == OutboxStatus.Pending && e.NextTry <= now )
			.ExecuteUpdateAsync( s => s.SetProperty( e => e.NextTry, now + lease ), cancellationToken );
		if ( claimed == 0 ) return;

		var email = await db.OutboxEmails.SingleAsync( e => e.Id == id, cancellationToken );

		try
		{
			await smtp.SendAsync( email.To, email.Subject, email.Text, cancellationToken, email.Bcc, email.Html, email.ToName );
			email.Attempts++;
			email.Status = OutboxStatus.Sent;
			email.SentAt = ClubTime.Now( time );
			email.LastError = null;
		}
		catch ( OperationCanceledException ) when ( cancellationToken.IsCancellationRequested )
		{
			email.NextTry = now;
			await db.SaveChangesAsync( CancellationToken.None );
			throw;
		}
		catch ( Exception ex )
		{
			email.Attempts++;
			email.LastError = ex.Message.Length > 500 ? ex.Message[ ..500 ] : ex.Message;
			if ( email.Attempts >= MaxAttempts ) email.Status = OutboxStatus.Failed;
			else email.NextTry = ClubTime.Now( time ) + RetryAfter;
		}

		await db.SaveChangesAsync( CancellationToken.None );
	}
}
