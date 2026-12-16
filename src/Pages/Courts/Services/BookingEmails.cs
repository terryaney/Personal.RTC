using System.Globalization;
using Microsoft.EntityFrameworkCore;
using N = Rtc.Web.Infrastructure.NotificationTexts;
using Detail = Rtc.Web.Infrastructure.NotificationLetter.Detail;

namespace Rtc.Web.Pages.Courts;

/// <summary>Who gets which booking email (Notifications) when a reservation or drop-in visit changes; queued while the change saves, sent once it has.</summary>
public static class BookingEmails
{
	/// <param name="Email">Null when the member has none, so no email goes.</param>
	/// <param name="Phone">Null when the member has none.</param>
	public sealed record Person( int MemberId, string Name, string FirstName, string? Email, string? Phone );

	/// <param name="Start">Minutes after midnight.</param>
	/// <param name="Courts">The courts it starts on.</param>
	/// <param name="Title">"Reservation", or the drop-in class's name.</param>
	/// <param name="Instructor">A private lesson's pro; null otherwise or when none is set.</param>
	public sealed record Snapshot( DateOnly Date, int Start, int End, IReadOnlyList<int> Courts, bool BallMachine, IReadOnlyList<Person> Players, BookingType Type, string Title, string? Instructor );

	/// <summary>The emails a reservation or a private lesson sends; other bookings send none of these.</summary>
	/// <param name="Noun">"reservation" or "lesson".</param>
	private sealed record Kinds( NotificationKind Confirmed, NotificationKind Changed, NotificationKind Cancelled, string Noun );

	private static Kinds? KindsFor( BookingType type ) => type switch
	{
		BookingType.Reservation => new( NotificationKind.ReservationConfirmed, NotificationKind.ReservationChanged, NotificationKind.ReservationCancelled, "reservation" ),
		BookingType.PrivateLesson => new( NotificationKind.LessonConfirmed, NotificationKind.LessonChanged, NotificationKind.LessonCancelled, "lesson" ),
		_ => null
	};

	/// <summary>Cancelled By when staff did it.</summary>
	public const string FrontDesk = "RTC Front Desk";

	/// <summary>The Closure row when a closure gave no reason.</summary>
	public const string StaffClosed = "Staff Closed";

	/// <summary>Needs <see cref="BookingParts.WithParts"/>; take it before the change for the old details.</summary>
	public static Snapshot Take( Booking booking ) => new(
		booking.Date,
		Minutes( booking.Start ),
		Minutes( booking.End ),
		[ .. booking.Segments.Where( s => s.Start == booking.Start ).Select( s => s.Court.Number ).Distinct().Order() ],
		booking.BallMachine,
		[ .. booking.Players.Where( p => p.Member is not null ).OrderBy( p => p.Sort ).DistinctBy( p => p.Member ).Select( p => Of( p.Member, p.Name ) ) ],
		booking.Type,
		BookingSave.Title( booking ),
		booking.Type == BookingType.PrivateLesson && !string.IsNullOrWhiteSpace( booking.Instructor ) ? booking.Instructor.Trim() : null );

	public static Person Of( Member member, string? name = null ) =>
		new( member.Id, name ?? $"{member.FirstName} {member.LastName}", member.FirstName, string.IsNullOrWhiteSpace( member.Email ) ? null : member.Email.Trim(), string.IsNullOrWhiteSpace( member.Phone ) ? null : member.Phone.Trim() );

	public static async Task<Person?> PersonAsync( RtcDbContext db, int memberId ) =>
		await db.Members.AsNoTracking().SingleOrDefaultAsync( m => m.Id == memberId ) is { } member ? Of( member ) : null;

	/// <summary>The emails one change sends, held until it has saved.</summary>
	/// <param name="bcc">Staff blind-copied on the first email sent; blank for none.</param>
	public sealed class Outbox( RtcDbContext db, IEmailSender email, Site site, DateTime now, string? bcc = null )
	{
		private readonly List<(NotificationKind Kind, Person To, Dictionary<string, string?> Values, IReadOnlyList<Detail> Details)> queue = [];
		private readonly List<string> unsent = [];

		public Site Site => site;

		public DateTime Now => now;

		/// <summary>Queues the email, its details ending with a link to Court Availability on <paramref name="date"/>.</summary>
		public void Add( NotificationKind kind, Person to, Dictionary<string, string?> values, IReadOnlyList<Detail> details, DateOnly date )
		{
			if ( to.Email is null ) unsent.Add( to.Phone is null ? $"{to.Name}: no email or phone on file" : $"{to.Name}: no email, call {to.Phone}" );
			else queue.Add( ( kind, to, values, [ .. details, N.LinkRow( kind, NotificationLetter.Link( WeekStrip.Path( site.Code, date, DateOnly.MinValue ) ) ) ] ) );
		}

		/// <param name="reason">"The reservation has already ended."</param>
		public void Skip( string reason ) => unsent.Add( reason );

		/// <summary>No Email Sent, for the save confirmation staff read: who a due email didn't reach, and why; empty when all went.</summary>
		public IReadOnlyList<BookingSave.Fact> Facts() => unsent.Count > 0 ? [ new BookingSave.Fact( "No Email Sent", [ .. unsent.Distinct() ] ) ] : [];

		public async Task SendAsync()
		{
			if ( queue.Count == 0 ) return;

			var texts = await N.LoadAsync( db );
			var copy = string.IsNullOrWhiteSpace( bcc ) ? null : bcc.Trim();

			foreach ( var (kind, to, values, details) in queue )
			{
				var letter = NotificationLetter.Build( texts[ kind ], texts[ NotificationKind.Signature ], to.FirstName, values, details );

				await email.SendAsync( to.Email!, letter.Subject, letter.Text, CancellationToken.None, copy, letter.Html, to.Name );
				copy = null;
			}

			queue.Clear();
		}
	}

	/// <summary>A reservation or private lesson made or changed: added players get Confirmed, players taken off get Cancelled, and the rest get Changed when anything they'd notice changed.</summary>
	/// <param name="before">Null for a new booking.</param>
	/// <param name="by">The member who made the change; null for staff.</param>
	public static void Saved( Outbox outbox, Snapshot? before, Snapshot after, string? by )
	{
		if ( KindsFor( after.Type ) is not { } kinds ) return;

		if ( Over( outbox, after ) && ( before is null || Over( outbox, before ) ) )
		{
			outbox.Skip( $"The {kinds.Noun} has already ended." );
			return;
		}

		if ( before is null || before.Type != after.Type )
		{
			foreach ( var player in after.Players ) Confirmed( outbox, kinds, after, player );
			return;
		}

		var stayed = after.Players.Where( p => before.Players.Any( b => b.MemberId == p.MemberId ) ).ToList();
		var added = after.Players.Where( p => !stayed.Contains( p ) ).ToList();
		var gone = before.Players.Where( b => after.Players.All( p => p.MemberId != b.MemberId ) ).ToList();

		if ( Moved( before, after ) || added.Count > 0 || gone.Count > 0 )
		{
			foreach ( var player in stayed ) Changed( outbox, kinds, before, after, player, gone );
		}

		foreach ( var player in added ) Confirmed( outbox, kinds, after, player );
		foreach ( var player in gone ) Cancelled( outbox, kinds, before, player, by );
	}

	/// <summary>A deleted reservation or private lesson: Cancelled to each player, with the Closure row when a closure removed it.</summary>
	/// <param name="booking">Needs <see cref="BookingParts.WithParts"/>; queue before its players are deleted.</param>
	public static void Deleted( Outbox outbox, Booking booking, string? reason, bool byClosure, string? by )
	{
		if ( KindsFor( booking.Type ) is not { } kinds ) return;

		var snapshot = Take( booking );
		if ( Over( outbox, snapshot ) ) return;

		foreach ( var player in snapshot.Players )
		{
			Cancelled( outbox, kinds, snapshot, player, by, byClosure, reason );
		}
	}

	/// <summary>A Closed booking over reservations and private lessons: Cancelled when it covers them, Changed when it shortens them or takes some of their courts; both with the Closure row.</summary>
	/// <param name="effects">Queue before <see cref="BookingClose.ApplyAsync"/>, which changes and deletes them.</param>
	public static void Closure( Outbox outbox, IReadOnlyList<BookingClose.Effect> effects, string? reason )
	{
		foreach ( var effect in effects )
		{
			if ( KindsFor( effect.Booking.Type ) is not { } kinds ) continue;

			var before = Take( effect.Booking );
			if ( Over( outbox, before ) ) continue;

			foreach ( var player in before.Players )
			{
				switch ( effect.Outcome )
				{
					case BookingClose.Outcome.Cancelled:
						Cancelled( outbox, kinds, before, player, null, true, reason );
						break;

					case BookingClose.Outcome.Shortened:
						Changed( outbox, kinds, before, before with { Start = effect.Start, End = effect.End }, player, [], true, reason );
						break;

					default:
						var after = before with { Courts = [ .. effect.Keep.Select( k => k.Segment.Court.Number ).Distinct().Order() ] };
						Changed( outbox, kinds, before, after, player, [], true, reason );
						break;
				}
			}
		}
	}

	/// <summary>Record Who Showed Up: added members get Spot Reserved before the class starts and Thanks once it has; members taken off before it starts get Spot Cancelled.</summary>
	public static void Attendance( Outbox outbox, Snapshot before, Snapshot after )
	{
		var started = outbox.Now >= after.Date.ToDateTime( Time( after.Start ) );

		foreach ( var player in after.Players.Where( p => before.Players.All( b => b.MemberId != p.MemberId ) ) )
		{
			DropIn( outbox, started ? NotificationKind.DropInThanks : NotificationKind.DropInReserved, after, player );
		}

		if ( started ) return;

		foreach ( var player in before.Players.Where( b => after.Players.All( p => p.MemberId != b.MemberId ) ) )
		{
			DropIn( outbox, NotificationKind.DropInCancelled, before, player );
		}
	}

	public static void DropIn( Outbox outbox, NotificationKind kind, Snapshot snapshot, Person player ) =>
		outbox.Add( kind, player, Values( outbox.Site, snapshot ), [ new( "Date", LongYear( snapshot.Date ) ), new( "Class Time", Range( snapshot.Start, snapshot.End ) ) ], snapshot.Date );

	private static void Confirmed( Outbox outbox, Kinds kinds, Snapshot booking, Person player )
	{
		var values = Values( outbox.Site, booking );
		outbox.Add( kinds.Confirmed, player, values,
			[ new( "Date", LongYear( booking.Date ) ), new( "Time", values[ N.Time ]! ), new( "Court", CourtLine( outbox.Site, booking ) ), .. Instructor( booking ), new( "Participants", Participants( booking, player ) ) ], booking.Date );
	}

	/// <param name="byClosure">A closure made the change: the Closure row follows the new values.</param>
	private static void Changed( Outbox outbox, Kinds kinds, Snapshot before, Snapshot after, Person player, IReadOnlyList<Person> gone, bool byClosure = false, string? reason = null )
	{
		var rows = new (string Label, string Was, string Now)[]
		{
			( "Date", LongYear( before.Date ), LongYear( after.Date ) ),
			( "Time", Range( before.Start, before.End ), Range( after.Start, after.End ) ),
			( "Court", CourtLine( outbox.Site, before ), CourtLine( outbox.Site, after ) )
		};
		var players = string.Join( ",", before.Players.Select( p => p.MemberId ).Order() ) != string.Join( ",", after.Players.Select( p => p.MemberId ).Order() );

		// Unchanged first, then every Original, then every New, so the called-out rows sit together.
		var details = new List<Detail>();
		details.AddRange( rows.Where( r => r.Was == r.Now ).Select( r => new Detail( r.Label, r.Now ) ) );
		details.AddRange( rows.Where( r => r.Was != r.Now ).Select( r => new Detail( $"Original {r.Label}", r.Was ) ) );
		details.AddRange( rows.Where( r => r.Was != r.Now ).Select( r => new Detail( $"New {r.Label}", r.Now, Changed: true ) ) );

		if ( byClosure ) details.Add( ClosureRow( reason ) );
		details.AddRange( Instructor( after ) );
		details.Add( new( "Participants", Participants( after, player ), Changed: players ) );
		if ( gone.Count > 0 ) details.Add( new( $"Left {char.ToUpperInvariant( kinds.Noun[ 0 ] )}{kinds.Noun[ 1.. ]}", string.Join( ", ", gone.Select( p => p.Name ) ), Changed: true ) );

		outbox.Add( kinds.Changed, player, Values( outbox.Site, after, reason ), details, after.Date );
	}

	/// <param name="byClosure">A closure removed it: the Closure row in place of Cancelled By.</param>
	private static void Cancelled( Outbox outbox, Kinds kinds, Snapshot booking, Person player, string? by, bool byClosure = false, string? reason = null ) =>
		outbox.Add( kinds.Cancelled, player, Values( outbox.Site, booking, reason ),
			[ new( "Date", LongYear( booking.Date ) ), new( "Original Time", Range( booking.Start, booking.End ) ), new( "Court", CourtSay( outbox.Site, booking.Courts ) ), .. Instructor( booking ), byClosure ? ClosureRow( reason ) : new( "Cancelled By", by ?? FrontDesk ) ], booking.Date );

	private static Detail ClosureRow( string? reason ) => new( "Closure", Reason( reason ) ?? StaffClosed, Changed: true );

	/// <returns>The reason as the emails say it, without its last period; null when blank.</returns>
	private static string? Reason( string? reason ) => string.IsNullOrWhiteSpace( reason ) ? null : reason.Trim().TrimEnd( '.' );

	private static Detail[] Instructor( Snapshot booking ) => booking.Type == BookingType.PrivateLesson ? [ new( "Instructor", booking.Instructor ?? "Not set" ) ] : [];

	private static Dictionary<string, string?> Values( Site site, Snapshot booking, string? reason = null ) => new( StringComparer.OrdinalIgnoreCase )
	{
		[ N.Court ] = CourtSay( site, booking.Courts ),
		[ N.Date ] = booking.Date.ToString( "dddd, MMMM d", CultureInfo.InvariantCulture ),
		[ N.Time ] = Range( booking.Start, booking.End ),
		[ N.Site ] = SiteName( site ),
		[ N.Program ] = booking.Type == BookingType.Program ? booking.Title : null,
		[ N.Reason ] = Reason( reason ),
		[ N.Instructor ] = booking.Type == BookingType.PrivateLesson ? booking.Instructor ?? "your instructor" : null
	};

	private static bool Moved( Snapshot before, Snapshot after ) =>
		before.Date != after.Date || before.Start != after.Start || before.End != after.End || before.BallMachine != after.BallMachine || !before.Courts.SequenceEqual( after.Courts );

	private static bool Over( Outbox outbox, Snapshot booking ) => booking.Date.ToDateTime( Time( booking.End ) ) <= outbox.Now;

	/// <returns>The recipient first, then the other players.</returns>
	private static string Participants( Snapshot booking, Person player ) =>
		string.Join( ", ", [ player.Name, .. booking.Players.Where( p => p.MemberId != player.MemberId ).Select( p => p.Name ) ] );

	private static string CourtLine( Site site, Snapshot booking ) => CourtSay( site, booking.Courts ) + ( booking.BallMachine ? " with Ball Machine" : "" );

	/// <returns>"Indoor Court 4", "Outdoor Courts 5 and 6".</returns>
	private static string CourtSay( Site site, IReadOnlyList<int> courts ) => courts.Count == 0 ? SiteName( site ) : $"{SiteName( site )} {BookingClose.CourtsSay( courts )}";

	private static string SiteName( Site site ) => site.Name.Replace( " Site", "", StringComparison.Ordinal );

	private static string LongYear( DateOnly date ) => date.ToString( "dddd, MMMM d, yyyy", CultureInfo.InvariantCulture );

	private static string Range( int from, int to ) => $"{Clock( from )}-{Clock( to )}";

	private static string Clock( int minutes ) => SiteHours.Clock( Time( minutes ) );

	private static TimeOnly Time( int minutes ) => new( minutes / 60 % 24, minutes % 60 );

	private static int Minutes( TimeOnly time ) => time.Hour * 60 + time.Minute;
}
