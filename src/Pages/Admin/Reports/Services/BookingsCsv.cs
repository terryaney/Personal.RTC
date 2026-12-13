using System.Globalization;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Courts;

namespace Rtc.Web.Pages.Admin.Reports;

internal static class BookingsCsv
{
	internal static readonly string[] Columns = [
		"Booking ID", "Site", "Date", "Start", "End", "Courts", "Type", "Group / Program / Instructor", "Status", "Booking Count",
		"Player", "Member / Guest", "Rate Type", "Court Rate", "Court Fee Pct", "Court Fee", "Visit Fee", "Guest Fee Waived", "Guest Fee", "Payment Method",
		"Ball Machine Rentals", "Ball Machine Fee", "Ball Machine Charged To", "Ball Machine Payment Method", "Closure Reason", "Desk Notes", "Booked By", "Booked On"
	];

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
		SiteHours.Day? day = null;
		var totals = new Totals();
		await foreach ( var booking in query.AsAsyncEnumerable().WithCancellation( cancellationToken ) )
		{
			if ( day?.Date != booking.Date ) day = hours.For( site.Id, booking.Date );
			foreach ( var row in PlayerRows( booking, site, day, lessons, totals, bookedBy ) ) yield return row;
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

	private static IEnumerable<string?[]> PlayerRows( Booking booking, Site site, SiteHours.Day day, LessonPrices lessons, Totals totals, Func<string, string> bookedBy )
	{
		var status = booking switch
		{
			{ MovedInside: true } => "Moved inside",
			{ Type: BookingType.Closed } => "Closed",
			_ when booking.Segments.Any( s => !day.Covers( s.Start, s.End ) ) => "Cancelled by closure",
			_ => "Booked"
		};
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
			var payment = player is null ? null : player.PaidBy?.ToString() ?? ( player.IsMember ? "Charge to Member" : "To Collect" );
			var assignedMachine = machineFee > 0 && player == machinePayer;
			yield return [
				booking.Id.ToString( CultureInfo.InvariantCulture ), site.Name, booking.Date.ToString( "yyyy-MM-dd", CultureInfo.InvariantCulture ),
				SiteHours.Clock( booking.Start ), SiteHours.Clock( booking.End ), courts, BookingSave.TypeName( booking.Type ), detail, status, first ? "1" : "0",
				player?.Name, player is null ? null : player.IsMember ? "Member" : "Guest", lesson ? "Private Lesson" : visit && player is not null ? "Per visit" : player?.CourtRate?.Name,
				player is not null && !visit ? Money( courtRate ) : null,
				booked && player is not null && !visit ? ( 100m / players.Count ).ToString( "0.##", CultureInfo.InvariantCulture ) + "%" : null, Money( courtFee ), Money( visitFee ),
				!lesson && !visit && player is { IsMember: false } ? ( player.GuestFeeWaived ? "Yes" : "No" ) : null, Money( guestFee ), payment,
				rental && first ? "1" : "0", assignedMachine ? Money( machineFee ) : "0.00",
				assignedMachine ? player?.Name : null, assignedMachine ? booking.BallMachinePaidBy?.ToString() ?? "To Collect" : null,
				status == "Cancelled by closure" ? day.Reason : booking.Reason, booking.Notes,
				bookedBy( booking.CreatedBy ), booking.CreatedAt.ToString( "yyyy-MM-dd h:mmtt", CultureInfo.InvariantCulture ).ToLowerInvariant()
			];
			first = false;
		}
	}

	private static string? Money( decimal? cents ) => ( cents / 100m )?.ToString( "0.00", CultureInfo.InvariantCulture );
}
