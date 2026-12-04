using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Members;
using Rtc.Web.Pages.Courts;

namespace Rtc.Web.Pages.Admin.Reports;

public static class GuestAudit
{
	public sealed record Row
	{
		public int MemberId { get; init; }
		public required string FirstName { get; init; }
		public required string LastName { get; init; }
		public string? Email { get; init; }
		public string? Phone { get; init; }
		public DateOnly LastVisit { get; init; }
		public int Visits { get; init; }
		public int Waived { get; init; }
		public long FeesCents { get; init; }
		public long PaidCents { get; init; }
		public long UnpaidCents => FeesCents - PaidCents;
	}

	public static IQueryable<Row> Query( RtcDbContext db, DateTime now, string view, string? filter )
	{
		var today = DateOnly.FromDateTime( now );
		var first = view switch { "7" => today.AddDays( -6 ), "30" => today.AddDays( -29 ), "all" => DateOnly.MinValue, _ => throw new ArgumentOutOfRangeException( nameof( view ) ) };
		var members = MemberSearch.Matching( db.Members.AsNoTracking(), filter );
		return BookingVisits.Query( db, now ).Where( p => !p.IsMember && p.Booking.Date >= first && members.Any( m => m.Id == p.MemberId ) )
			.GroupBy( p => new { p.MemberId, p.Member.FirstName, p.Member.LastName, p.Member.Email, p.Member.Phone } )
			.Select( g => new Row
			{
				MemberId = g.Key.MemberId, FirstName = g.Key.FirstName, LastName = g.Key.LastName, Email = g.Key.Email, Phone = g.Key.Phone,
				LastVisit = g.Max( p => p.Booking.Date ), Visits = g.Count(), Waived = g.Count( p => p.Booking.Type == BookingType.Reservation && p.GuestFeeWaived ),
				FeesCents = g.Sum( p => p.Booking.Type != BookingType.Reservation || p.GuestFeeWaived ? 0L : p.GuestFeeCents ),
				PaidCents = g.Sum( p => p.Booking.Type != BookingType.Reservation || p.GuestFeeWaived || p.PaidBy == null ? 0L : p.GuestFeeCents )
			} )
			.OrderBy( r => r.LastName ).ThenBy( r => r.FirstName ).ThenBy( r => r.MemberId );
	}
}
