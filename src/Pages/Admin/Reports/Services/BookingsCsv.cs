using System.Globalization;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Courts;

namespace Rtc.Web.Pages.Admin.Reports;

internal static class BookingsCsv
{
	internal static readonly string[] Columns = [
		"Booking ID", "Site", "Date", "Start", "End", "Courts", "Type", "Group / Program / Instructor", "Status", "Booking Count",
		"Player", "Member / Guest", "Rate Type", "Court Rate", "Court Fee Pct", "Court Fee", "Visit Fee", "Guest Fee Waived", "Guest Fee", "Payment Method", "Guest Paid By",
		"Ball Machine Rentals", "Ball Machine Fee", "Ball Machine Charged To", "Ball Machine Payment Method", "Closure Reason", "Closure Change", "Desk Notes", "Booked By", "Booked On"
	];

	private const string CancelledByClosure = "Cancelled by closure";

	/// <param name="bookedBy">A booking's CreatedBy (a staff email, or "import") as the name to show.</param>
	internal static async IAsyncEnumerable<string?[]> Rows( RtcDbContext db, Site site, DateOnly first, DateOnly last, Func<string, string> bookedBy,
		[EnumeratorCancellation] CancellationToken cancellationToken = default )
	{
		var hours = await SiteHours.LoadAsync( db, first, last );
		var lessons = await LessonPrices.LoadAsync( db );
		var query = db.Bookings.AsNoTracking().Where( b => b.SiteId == site.Id && b.Date >= first && b.Date <= last )
			.Include( b => b.PctGroup ).Include( b => b.Segments ).ThenInclude( s => s.Court )
			.Include( b => b.Players ).ThenInclude( p => p.CourtRate ).AsSplitQuery()
			.OrderBy( b => b.Date ).ThenBy( b => b.Start ).ThenBy( b => b.Id );
		var closures = await db.BookingAudits.AsNoTracking()
			.Where( a => a.SiteId == site.Id && a.ByClosure && a.Date >= first && a.Date <= last && a.BookingId != null )
			.OrderBy( a => a.Id )
			.ToListAsync( cancellationToken );
		var changed = closures.Where( a => a.Action != BookingAuditAction.Deleted ).ToLookup( a => a.BookingId!.Value );
		var cancelled = new Queue<BookingAudit>( closures
			.Where( a => a.Action == BookingAuditAction.Deleted && a.Details is DeletedBookingDetails d && ( a.Type == PctType || d.BallMachinePaid is not null || d.Players.Any( p => p.Paid is not null ) ) )
			.OrderBy( a => a.Date ).ThenBy( a => a.Start ).ThenBy( a => a.BookingId ) );

		SiteHours.Day? day = null;
		var totals = new Totals();
		await foreach ( var booking in query.AsAsyncEnumerable().WithCancellation( cancellationToken ) )
		{
			while ( cancelled.TryPeek( out var gone ) && ( gone.Date, gone.Start ).CompareTo( ( booking.Date, booking.Start ) ) <= 0 )
			{
				foreach ( var row in CancelledRows( cancelled.Dequeue(), site ) ) yield return row;
			}

			if ( day?.Date != booking.Date ) day = hours.For( site.Id, booking.Date );
			foreach ( var row in PlayerRows( booking, site, day, lessons, totals, bookedBy, changed[ booking.Id ].ToList() ) ) yield return row;
		}
		while ( cancelled.TryDequeue( out var gone ) )
		{
			foreach ( var row in CancelledRows( gone, site ) ) yield return row;
		}
		yield return [];
		yield return totals.Row();
	}

	private sealed class Totals
	{
		public int Bookings;
		public int Rentals;
		public decimal MachineFees;
		public decimal CourtFees;
		public decimal VisitFees;
		public decimal GuestFees;

		public string?[] Row()
		{
			var row = new string?[Columns.Length];
			row[Array.IndexOf( Columns, "Status" )] = "Totals";
			row[Array.IndexOf( Columns, "Booking Count" )] = Bookings.ToString( CultureInfo.InvariantCulture );
			row[Array.IndexOf( Columns, "Ball Machine Rentals" )] = Rentals.ToString( CultureInfo.InvariantCulture );
			row[Array.IndexOf( Columns, "Ball Machine Fee" )] = Money( MachineFees );
			row[Array.IndexOf( Columns, "Court Fee" )] = Money( CourtFees );
			row[Array.IndexOf( Columns, "Visit Fee" )] = Money( VisitFees );
			row[Array.IndexOf( Columns, "Guest Fee" )] = Money( GuestFees );
			return row;
		}
	}

	/// <param name="closures">The booking's closure audit rows: a Closed booking shortened it, took a court, or split it off another.</param>
	private static IEnumerable<string?[]> PlayerRows( Booking booking, Site site, SiteHours.Day day, LessonPrices lessons, Totals totals, Func<string, string> bookedBy, IReadOnlyList<BookingAudit> closures )
	{
		var status = booking switch
		{
			{ MovedInside: true } => "Moved inside",
			{ Type: BookingType.Closed } => "Closed",
			_ when booking.Segments.Any( s => !day.Covers( s.Start, s.End ) ) => CancelledByClosure,
			_ => "Booked"
		};
		var callout = closures.Count > 0 && ( booking.Type == BookingType.Pct || booking.BallMachinePaidBy is not null || booking.Players.Any( p => p.PaidBy is not null ) );
		var closureChange = callout ? string.Join( " | ", closures.Select( Change ).OfType<string>() ) : null;
		var closureReason = status == CancelledByClosure ? day.Reason : booking.Reason ?? ( callout ? closures[ ^1 ].Reason : null );
		var booked = status == "Booked";
		var courtHours = booking.Segments.Sum( s => (decimal)( s.End - s.Start ).TotalMinutes ) / 60m;
		var players = booking.Players.OrderBy( p => p.Sort ).ThenBy( p => p.Id ).ToList();
		var rental = booked && booking.BallMachine;
		var machineFee = rental ? booking.MachineCharge( site.BallMachineFeeCents ) : 0;
		totals.Bookings++;
		if ( rental ) totals.Rentals++;
		totals.MachineFees += machineFee;
		var machinePayer = players.FirstOrDefault( p => !p.IsMember );
		var courts = BookingParts.Courts( booking );
		var detail = BookingParts.Detail( booking );
		var first = true;
		var lesson = booking.Type == BookingType.PrivateLesson;
		var minutes = (int)( booking.End - booking.Start ).TotalMinutes;
		foreach ( var player in players.DefaultIfEmpty() )
		{
			var visit = booking.Type == BookingType.Program;
			var lessonPrice = lesson && player is not null ? player.CourtRateId is null ? player.RateCents : lessons.Amount( player.IsMember, minutes ) : null;
			var courtFee = booked && !visit && player is not null ? ( lesson ? lessonPrice : player.RateCents * courtHours ) / players.Count : 0;
			var courtRate = lesson ? ( minutes > 0 ? lessonPrice * 60m / minutes : null ) : player?.RateCents;
			var guestFee = booked && !lesson && player is { IsMember: false, GuestFeeWaived: false } ? player.GuestFeeCents : 0;
			var visitFee = booked && visit ? player?.RateCents ?? 0 : 0;
			if ( courtFee.HasValue ) courtFee = decimal.Round( courtFee.Value, 0, MidpointRounding.ToEven );
			totals.CourtFees += courtFee ?? 0;
			totals.VisitFees += visitFee;
			totals.GuestFees += guestFee;
			var payment = player is null ? null : player.PaidBy?.ToString() ?? ( player.IsMember ? nameof( PaymentMethod.Charge ) : "To Collect" );
			var assignedMachine = machineFee > 0 && player == machinePayer;
			yield return [
				booking.Id.ToString( CultureInfo.InvariantCulture ), site.Name, booking.Date.ToString( "yyyy-MM-dd", CultureInfo.InvariantCulture ),
				SiteHours.Clock( booking.Start ), SiteHours.Clock( booking.End ), courts, BookingSave.TypeName( booking.Type ), detail, status, first ? "1" : "0",
				player?.Name, player is null ? null : player.IsMember ? "Member" : "Guest", lesson ? "Private Lesson" : visit && player is not null ? "Per visit" : player?.CourtRate?.Name,
				player is not null && !visit ? Money( courtRate ) : null,
				booked && player is not null && !visit ? ( 100m / players.Count ).ToString( "0.##", CultureInfo.InvariantCulture ) + "%" : null, Money( courtFee ), Money( visitFee ),
				!lesson && !visit && booking.Type != BookingType.BirthdayParty && player is { IsMember: false } ? ( player.GuestFeeWaived ? "Yes" : "No" ) : null, Money( guestFee ), payment, player is null ? null : BookingParts.Payer( booking, player ),
				rental && first ? "1" : "0", assignedMachine ? Money( machineFee ) : "0.00",
				assignedMachine ? player?.Name : null, assignedMachine ? booking.BallMachinePaidBy?.ToString() ?? "To Collect" : null,
				closureReason, closureChange, booking.Notes,
				bookedBy( booking.CreatedBy ), booking.CreatedAt.ToString( "yyyy-MM-dd h:mmtt", CultureInfo.InvariantCulture ).ToLowerInvariant()
			];
			first = false;
		}
	}

	private static readonly string PctType = BookingSave.TypeName( BookingType.Pct );

	/// <returns>"Time was 9am-11am; Courts was 1, 2" or "Split off by closure"; null for a closure row that changed neither.</returns>
	private static string? Change( BookingAudit audit ) => audit.Details switch
	{
		CreatedDetails => "Split off by closure",
		ChangedDetails changed when changed.Changes.Where( c => c.Player is null && c.Field is "Time" or "Courts" ).ToList() is { Count: > 0 } moved =>
			string.Join( "; ", moved.Select( c => $"{c.Field} was {c.Before}" ) ),
		_ => null
	};

	/// <summary>A booking a Closed booking cancelled, from its audit row: its players with what they paid, no charges, so staff can refund or credit them.</summary>
	private static IEnumerable<string?[]> CancelledRows( BookingAudit audit, Site site )
	{
		var details = (DeletedBookingDetails)audit.Details;
		var first = true;

		foreach ( var player in details.Players.Cast<AuditPlayer?>().DefaultIfEmpty() )
		{
			var row = new string?[Columns.Length];
			void Set( string column, string? value ) => row[ Array.IndexOf( Columns, column ) ] = value;

			Set( "Booking ID", audit.BookingId?.ToString( CultureInfo.InvariantCulture ) );
			Set( "Site", site.Name );
			Set( "Date", audit.Date.ToString( "yyyy-MM-dd", CultureInfo.InvariantCulture ) );
			Set( "Start", SiteHours.Clock( audit.Start ) );
			Set( "End", SiteHours.Clock( audit.End ) );
			Set( "Courts", audit.Courts );
			Set( "Type", audit.Type );
			Set( "Group / Program / Instructor", audit.GroupProgramInstructor );
			Set( "Status", CancelledByClosure );
			Set( "Booking Count", "0" );
			Set( "Player", player?.Name );
			Set( "Member / Guest", player?.MemberOrGuest );
			Set( "Rate Type", player?.RateType );
			Set( "Court Fee", "0.00" );
			Set( "Visit Fee", "0.00" );
			Set( "Guest Fee", "0.00" );
			Set( "Payment Method", player?.Paid );
			Set( "Guest Paid By", player?.Payer );
			Set( "Ball Machine Rentals", "0" );
			Set( "Ball Machine Fee", "0.00" );
			if ( first ) Set( "Ball Machine Payment Method", details.BallMachinePaid );
			Set( "Closure Reason", audit.Reason );
			Set( "Closure Change", "Cancelled" );

			yield return row;
			first = false;
		}
	}

	private static string? Money( decimal? cents ) => ( cents / 100m )?.ToString( "0.00", CultureInfo.InvariantCulture );
}
