using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Rtc.Web.Infrastructure;

/// <summary>Every save that adds, changes or deletes a booking, player or court must add a <see cref="BookingAudit"/> row: Development refuses the save, other environments log an error and let it through.</summary>
public sealed partial class BookingAuditCheck( IHostEnvironment environment, ILogger<BookingAuditCheck> logger ) : SaveChangesInterceptor
{
	public override InterceptionResult<int> SavingChanges( DbContextEventData eventData, InterceptionResult<int> result )
	{
		Check( eventData.Context );
		return result;
	}

	public override ValueTask<InterceptionResult<int>> SavingChangesAsync( DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default )
	{
		Check( eventData.Context );
		return ValueTask.FromResult( result );
	}

	private void Check( DbContext? context )
	{
		if ( context is not RtcDbContext { AuditExempt: false, AuditSkipped: false } db ) return;

		var entries = db.ChangeTracker.Entries().Where( e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted ).ToList();
		if ( entries.Any( e => e.Entity is BookingAudit && e.State == EntityState.Added ) ) return;

		var bookings = entries
			.Select( e => e.Entity switch { Booking b => b.Id, BookingPlayer p => p.BookingId, BookingSegment s => s.BookingId, _ => (int?)null } )
			.OfType<int>()
			.Distinct()
			.ToList();
		if ( bookings.Count == 0 ) return;

		var ids = string.Join( ", ", bookings.Select( id => id == 0 ? "new" : id.ToString( System.Globalization.CultureInfo.InvariantCulture ) ) );
		if ( environment.IsDevelopment() ) throw new InvalidOperationException( $"Booking {ids} changed without a BookingAudit row." );

		LogUnaudited( ids );
	}

	[LoggerMessage( Level = LogLevel.Error, Message = "Booking {ids} changed without a BookingAudit row" )]
	private partial void LogUnaudited( string ids );
}
