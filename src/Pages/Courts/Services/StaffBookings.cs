using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Courts;

/// <summary>The staff Full Schedule's bookings: every player, guests marked (G), the ball machine and court moves (RTC-04). Staff screens only; public pages read <see cref="PublicBookingView"/>.</summary>
public static class StaffBookings
{
	private sealed record Segment( int BookingId, BookingType Type, int Court, TimeOnly Start, TimeOnly End, string? GroupName, ProgramNames.Link Program, string? CourtDisplay, string? Instructor, string? Reason, bool BallMachine, bool Repeats, bool DropIn, int? MaxDropIns, List<string> Players );

	/// <param name="except">A booking being edited, left out; null for none.</param>
	public static async Task<IReadOnlyList<CourtSchedule.Item>> ListAsync( RtcDbContext db, int siteId, DateOnly date, int? except = null )
	{
		var segments = await db.BookingSegments.AsNoTracking()
			.Where( s => s.Booking.SiteId == siteId && s.Booking.Date == date && !s.Booking.MovedInside && s.BookingId != except )
			.Select( s => new Segment(
				s.BookingId,
				s.Booking.Type,
				s.Court.Number,
				s.Start,
				s.End,
				s.Booking.PctGroup != null ? s.Booking.PctGroup.Name : null,
				new ProgramNames.Link( s.Booking.SiteProgramId, s.Booking.ProgramScheduleKey, s.Booking.ProgramLevelKey, s.Booking.EventId, s.Booking.ProgramName, s.Booking.ProgramSchedule, s.Booking.ProgramLevel ),
				s.Booking.CourtDisplay,
				s.Booking.Instructor,
				s.Booking.Reason,
				s.Booking.BallMachine,
				s.Booking.SeriesId != null,
				s.Booking.Type == BookingType.Program && s.Booking.SiteProgram != null && s.Booking.SiteProgram.RecordDropInNames,
				s.Booking.SiteProgram != null ? s.Booking.SiteProgram.MaxDropIns : null,
				s.Booking.Players
					.OrderBy( p => p.Sort )
					.Select( p => p.Member.FirstName + " " + p.Member.LastName + ( !p.IsMember ? " (G)" : "" ) )
					.ToList()
			) )
			.ToListAsync();

		var items = new List<CourtSchedule.Item>();
		var names = segments.Any( s => s.Type == BookingType.Program ) ? await ProgramNames.LoadAsync( db, siteId ) : null;

		foreach ( var booking in segments.GroupBy( s => s.BookingId ) )
		{
			var stretches = booking.GroupBy( s => ( s.Start, s.End ) ).OrderBy( g => g.Key.Start ).ToList();
			var flow = BookingSave.StretchesOf( booking.Select( s => ( s.Court, Minutes( s.Start ), Minutes( s.End ) ) ) );
			var steps = flow.Zip( flow.Skip( 1 ) ).ToList();
			var changes = steps.Any( p => p.First.Courts.Intersect( p.Second.Courts ).Any() ) ? string.Join( ", ", steps.Select( p => Change( p.First, p.Second ) ) ) : null;

			for ( var k = 0; k < stretches.Count; k++ )
			{
				var move = changes ?? ( stretches.Count < 2 ? null
					: k < stretches.Count - 1 ? $"moves to {Courts( stretches[ k + 1 ] )} at {Short( stretches[ k + 1 ].Key.Start )}"
					: $"moved from {Courts( stretches[ k - 1 ] )}" );

				foreach ( var s in stretches[ k ] )
				{
					var players = s.Players.Count == 0 ? null : string.Join( ", ", s.Players );

					var (title, who) = s.Type switch
					{
						BookingType.Reservation => ( "Reservation", CourtSchedule.Join( players, move ) ),
						BookingType.PrivateLesson => ( $"Private · {( string.IsNullOrWhiteSpace( s.Instructor ) ? "no instructor" : s.Instructor )}", CourtSchedule.Join( players, move ) ),
						BookingType.BirthdayParty => ( "Birthday Party", CourtSchedule.Join( players, move ) ),
						BookingType.Pct => ( s.GroupName ?? PctGroup.DefaultLabel, CourtSchedule.Join( move ) ),
						BookingType.Program => ( names!.For( s.Program ).BookingTitle ?? "Class", CourtSchedule.Join( s.CourtDisplay, s.DropIn && s.MaxDropIns is { } cap ? $"{s.Players.Count} of {cap} spots filled" : null, move ) ),
						_ => ( "Closed", CourtSchedule.Join( s.Reason, move ) )
					};

					items.Add( new CourtSchedule.Item( s.BookingId, s.Type, s.Court, s.Start, s.End, title, who, s.Repeats, s.DropIn, BallMachine: s.Type == BookingType.Reservation && s.BallMachine ) );
				}
			}
		}

		return items;

		static string Courts( IEnumerable<Segment> stretch )
		{
			var numbers = stretch.Select( s => s.Court ).Order().ToList();

			return numbers.Count == 1 ? $"Court {numbers[ 0 ]}" : $"Courts {string.Join( ", ", numbers )}";
		}

		static string Short( TimeOnly time ) => Availability.Short( Minutes( time ) );
		static int Minutes( TimeOnly time ) => time.Hour * 60 + time.Minute;

		static string Change( BookingSave.Stretch from, BookingSave.Stretch to )
		{
			var at = Availability.Short( to.Start );
			if ( !from.Courts.Intersect( to.Courts ).Any() ) return $"moves to {Numbers( to.Courts )} at {at}";

			var joins = to.Courts.Except( from.Courts ).ToList();
			var leaves = from.Courts.Except( to.Courts ).ToList();
			return string.Join( ", ", new[]
			{
				joins.Count == 0 ? null : $"{Numbers( joins )} {( joins.Count == 1 ? "joins" : "join" )} at {at}",
				leaves.Count == 0 ? null : $"{Numbers( leaves )} {( leaves.Count == 1 ? "leaves" : "leave" )} at {at}"
			}.OfType<string>() );
		}

		static string Numbers( IReadOnlyList<int> numbers ) => numbers.Count == 1 ? $"Court {numbers[ 0 ]}" : $"Courts {string.Join( ", ", numbers )}";
	}
}
