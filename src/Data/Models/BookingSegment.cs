namespace Rtc.Web.Data;

/// <summary>One court for one stretch of a booking: a booking on Courts 1 and 2 has two, a move from Court 4 to Court 3 has two.</summary>
public class BookingSegment
{
	public const int SlotMinutes = 30;

	public int Id { get; set; }
	public int BookingId { get; set; }
	public Booking Booking { get; set; } = null!;
	public int CourtId { get; set; }
	public Court Court { get; set; } = null!;
	public TimeOnly Start { get; set; }
	public TimeOnly End { get; set; }
	/// <summary>The half hours this segment holds; deleted when the booking stops holding the court (cancelled, moved inside).</summary>
	public List<BookingSlot> Slots { get; set; } = [];

	/// <summary>Sets <see cref="Slots"/> from <see cref="Court"/>, the booking's date and the segment's times.</summary>
	public void FillSlots( DateOnly date )
	{
		Slots.Clear();

		for ( var minute = Minutes( Start ); minute < Minutes( End ); minute += SlotMinutes )
		{
			Slots.Add( new BookingSlot { Court = Court, Date = date, Slot = minute / SlotMinutes } );
		}
	}

	private static int Minutes( TimeOnly time ) => time.Hour * 60 + time.Minute;
}

/// <summary>One court's half hour on one date, unique, so two bookings can never hold it even if the conflict check is bypassed.</summary>
public class BookingSlot
{
	public int Id { get; set; }
	public int BookingSegmentId { get; set; }
	public BookingSegment BookingSegment { get; set; } = null!;
	public int CourtId { get; set; }
	public Court Court { get; set; } = null!;
	public DateOnly Date { get; set; }
	/// <summary>Half hours after midnight club time: 0 is 12:00am, 33 is 4:30pm.</summary>
	public int Slot { get; set; }
}
