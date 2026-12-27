using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using N = Rtc.Web.Infrastructure.NotificationTexts;
using Detail = Rtc.Web.Infrastructure.NotificationLetter.Detail;

namespace Rtc.Web.Pages.Courts;

/// <summary>Who gets which booking email (Notifications) when a reservation or drop-in visit changes; held with the change's save for <see cref="Hold"/>, so quick further changes send one email of what changed overall.</summary>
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
		BookingType.Reservation or BookingType.BirthdayParty => new( NotificationKind.ReservationConfirmed, NotificationKind.ReservationChanged, NotificationKind.ReservationCancelled, "reservation" ),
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

	/// <summary>How long a booking email waits for further changes to the same booking before it goes.</summary>
	public static readonly TimeSpan Hold = TimeSpan.FromMinutes( 2 );

	private static readonly JsonSerializerOptions json = new( JsonSerializerDefaults.Web ) { Converters = { new JsonStringEnumConverter() } };

	/// <param name="Before">Null for a new booking.</param>
	/// <param name="After">Null for a deleted booking.</param>
	/// <param name="By">The member who made the change; null for staff.</param>
	private sealed record Change( int BookingId, EmailFlow Flow, Snapshot? Before, Snapshot? After, string? By, string? Reason, bool ByClosure );

	private sealed record Email( NotificationKind Kind, Person To, Dictionary<string, string?> Values, IReadOnlyList<Detail> Details );

	/// <summary>The emails one request's booking changes send, held per member in <see cref="EmailHold"/> rows saved with the change.</summary>
	/// <param name="bcc">Staff blind-copied on the first email released; blank for none.</param>
	public sealed class Outbox( RtcDbContext db, EmailOutbox mail, Site site, DateTime now, string? bcc = null )
	{
		private readonly List<Change> changes = [];
		private readonly List<string> unsent = [];

		/// <param name="before">Null for a new booking.</param>
		/// <param name="by">The member who made the change; null for staff.</param>
		public void Saved( int bookingId, Snapshot? before, Snapshot after, string? by ) => Record( new( bookingId, EmailFlow.Booking, before, after, by, null, false ) );

		/// <param name="booking">Needs <see cref="BookingParts.WithParts"/>; record it before its players are deleted.</param>
		public void Deleted( Booking booking, string? reason, bool byClosure, string? by ) => Record( new( booking.Id, EmailFlow.Booking, Take( booking ), null, by, reason, byClosure ) );

		/// <summary>A Closed booking over reservations and private lessons: Cancelled when it covers them, Changed when it shortens them or takes some of their courts; both with the Closure row.</summary>
		/// <param name="effects">Record before <see cref="BookingClose.ApplyAsync"/>, which changes and deletes them.</param>
		public void Closure( IReadOnlyList<BookingClose.Effect> effects, string? reason )
		{
			foreach ( var effect in effects )
			{
				var before = Take( effect.Booking );
				var after = effect.Outcome switch
				{
					BookingClose.Outcome.Cancelled => null,
					BookingClose.Outcome.Shortened => before with { Start = effect.Start, End = effect.End },
					_ => before with { Courts = [ .. effect.Keep.Select( k => k.Segment.Court.Number ).Distinct().Order() ] }
				};
				Record( new( effect.Booking.Id, EmailFlow.Booking, before, after, null, reason, true ) );
			}
		}

		/// <summary>A drop-in class's names changed, by Record Who Showed Up or a member's I Am Coming or I Have to Cancel.</summary>
		public void Attendance( int bookingId, Snapshot before, Snapshot after ) => Record( new( bookingId, EmailFlow.DropIn, before, after, null, null, false ) );

		/// <summary>No Email Sent, for the save confirmation staff read: who a due email won't reach, and why; empty when all will go.</summary>
		public IReadOnlyList<BookingSave.Fact> Facts() => unsent.Count > 0 ? [ new BookingSave.Fact( "No Email Sent", [ .. unsent.Distinct() ] ) ] : [];

		private void Record( Change change )
		{
			changes.Add( change );
			unsent.AddRange( Letters.For( site, now, change ).Unsent );
		}

		/// <summary>Adds or updates each emailed member's hold, keeping the booking as they last heard of it; the caller's save writes them.</summary>
		public async Task HoldAsync()
		{
			if ( changes.Count == 0 ) return;

			var root = mail.Root();
			var copy = string.IsNullOrWhiteSpace( bcc ) ? null : bcc.Trim();
			var ids = changes.Select( c => c.BookingId ).Distinct().ToList();
			var holds = await db.EmailHolds.Where( h => ids.Contains( h.BookingId ) ).ToListAsync();

			foreach ( var change in changes )
			{
				var emailed = Letters.For( site, now, change ).Emails.Select( e => e.To.MemberId ).ToHashSet();
				var held = holds.Where( h => h.BookingId == change.BookingId ).ToList();

				foreach ( var memberId in emailed.Where( id => held.All( h => h.MemberId != id ) ) )
				{
					var hold = new EmailHold { SiteId = site.Id, BookingId = change.BookingId, MemberId = memberId, Flow = change.Flow, Before = Write( change.Before ) };
					db.EmailHolds.Add( hold );
					holds.Add( hold );
					held.Add( hold );
				}

				foreach ( var hold in held )
				{
					hold.After = Write( change.After );
					hold.ChangedAt = now;
					hold.Root = root;

					// Who changed it and why only follow a change that emails this member: another player's change mustn't sign their Cancelled.
					if ( !emailed.Contains( hold.MemberId ) ) continue;

					hold.By = change.By;
					hold.Reason = change.Reason;
					hold.ByClosure = change.ByClosure;
					hold.Bcc = copy ?? hold.Bcc;
					hold.HoldUntil = now + Hold;
				}
			}

			changes.Clear();
		}
	}

	/// <summary>How long an open Edit Booking dialog holds its booking's emails.</summary>
	public static readonly TimeSpan EditHold = TimeSpan.FromMinutes( 5 );

	/// <param name="Was">The hold's time before the dialog opened.</param>
	/// <param name="Set">The time the dialog set; a hold no longer at it was changed since.</param>
	public sealed record Paused( int Id, DateTime Was, DateTime Set );

	/// <summary>Edit Booking opened: the booking's holds wait at least <see cref="EditHold"/> from now.</summary>
	public static async Task<IReadOnlyList<Paused>> PauseAsync( RtcDbContext db, int bookingId, DateTime now )
	{
		var until = new DateTime( ( now + EditHold ).Ticks / TimeSpan.TicksPerSecond * TimeSpan.TicksPerSecond, now.Kind );
		await using var transaction = await db.Database.BeginTransactionAsync();
		var holds = await db.EmailHolds.Where( h => h.BookingId == bookingId && h.HoldUntil < until ).ToListAsync();
		var paused = holds.Select( h => new Paused( h.Id, h.HoldUntil, until ) ).ToList();
		holds.ForEach( h => h.HoldUntil = until );
		await db.SaveChangesAsync();
		await transaction.CommitAsync();
		return paused;
	}

	/// <summary>Edit Booking closed. Holds the dialog's change didn't touch go back to their own time; after a save, one whose own time has passed sends now.</summary>
	/// <returns>True when a hold is now due.</returns>
	public static async Task<bool> ResumeAsync( RtcDbContext db, int bookingId, IReadOnlyList<Paused> paused, bool saved, DateTime now )
	{
		if ( paused.Count == 0 ) return false;

		var ids = paused.Select( p => p.Id ).ToList();
		await using var transaction = await db.Database.BeginTransactionAsync();
		var holds = await db.EmailHolds.Where( h => h.BookingId == bookingId && ids.Contains( h.Id ) ).ToListAsync();
		foreach ( var hold in holds )
		{
			var p = paused.First( p => p.Id == hold.Id );
			if ( hold.HoldUntil == p.Set ) hold.HoldUntil = p.Was;
			else if ( saved && p.Was <= now ) hold.HoldUntil = now;
		}
		await db.SaveChangesAsync();
		await transaction.CommitAsync();
		return holds.Any( h => h.HoldUntil <= now );
	}

	/// <summary>Turns holds due by <paramref name="now"/> into Pending <see cref="OutboxEmail"/> rows: each member gets what changed between the booking they last heard of and the booking now, which may be nothing.</summary>
	/// <param name="all">Releases every hold, due or not, as the app shuts down.</param>
	public static async Task ReleaseAsync( RtcDbContext db, RtcOptions options, DateTime now, bool all )
	{
		// Begins IMMEDIATE on SQLite, so another process releasing at the same time waits and then finds the holds gone.
		await using var transaction = await db.Database.BeginTransactionAsync();
		var holds = await db.EmailHolds.Where( h => all || h.HoldUntil <= now ).OrderBy( h => h.BookingId ).ThenBy( h => h.Id ).ToListAsync();
		if ( holds.Count == 0 ) return;

		var texts = await N.LoadAsync( db );
		var dashboard = DataValues.ByName( await DataValues.LoadAsync( db ) );
		var siteIds = holds.Select( h => h.SiteId ).Distinct().ToList();
		var sites = await db.Sites.AsNoTracking().Where( s => siteIds.Contains( s.Id ) ).ToDictionaryAsync( s => s.Id );

		foreach ( var booking in holds.GroupBy( h => h.BookingId ) )
		{
			var copy = booking.Select( h => h.Bcc ).FirstOrDefault( b => !string.IsNullOrWhiteSpace( b ) );

			foreach ( var hold in booking )
			{
				if ( !sites.TryGetValue( hold.SiteId, out var site ) ) continue;

				var change = new Change( hold.BookingId, hold.Flow, Read( hold.Before ), Read( hold.After ), hold.By, hold.Reason, hold.ByClosure );

				foreach ( var email in Letters.For( site, hold.ChangedAt, change ).Emails.Where( e => e.To.MemberId == hold.MemberId ) )
				{
					var letter = NotificationLetter.Build( N.For( options, texts[ email.Kind ] ), texts[ NotificationKind.Signature ], email.To.FirstName, N.WithDashboard( email.Values, dashboard ), N.For( options, email.Details ) );

					db.OutboxEmails.Add( new OutboxEmail
					{
						SiteId = hold.SiteId,
						BookingId = hold.BookingId,
						MemberId = hold.MemberId,
						Kind = email.Kind,
						To = email.To.Email!,
						ToName = email.To.Name,
						Bcc = copy,
						Subject = letter.Subject,
						Text = letter.Text.Replace( NotificationLetter.SiteRoot, hold.Root, StringComparison.Ordinal ),
						Html = letter.Html.Replace( NotificationLetter.SiteRoot, hold.Root, StringComparison.Ordinal ),
						Status = OutboxStatus.Pending,
						NextTry = now,
						CreatedAt = now
					} );
					copy = null;
				}
			}
		}

		db.EmailHolds.RemoveRange( holds );
		await db.SaveChangesAsync();
		await transaction.CommitAsync();
	}

	private static string? Write( Snapshot? snapshot ) => snapshot is null ? null : JsonSerializer.Serialize( snapshot, json );

	private static Snapshot? Read( string? text ) => text is null ? null : JsonSerializer.Deserialize<Snapshot>( text, json );

	/// <summary>The emails one change works out to, and who they can't reach.</summary>
	private sealed class Letters( Site site, DateTime now )
	{
		public List<Email> Emails { get; } = [];

		public List<string> Unsent { get; } = [];

		public Site Site => site;

		public DateTime Now => now;

		public static Letters For( Site site, DateTime now, Change change )
		{
			var letters = new Letters( site, now );

			if ( change.Flow == EmailFlow.DropIn )
			{
				if ( change.Before is { } before && change.After is { } after ) Attendance( letters, before, after );
			}
			else if ( change.After is { } after ) Saved( letters, change.Before, after, change.By, change.ByClosure, change.Reason );
			else if ( change.Before is { } before ) Deleted( letters, before, change.Reason, change.ByClosure, change.By );

			return letters;
		}

		/// <summary>Adds the email, its details ending with a link to Court Availability on <paramref name="date"/>.</summary>
		public void Add( NotificationKind kind, Person to, Dictionary<string, string?> values, IReadOnlyList<Detail> details, DateOnly date )
		{
			if ( to.Email is null ) Unsent.Add( to.Phone is null ? $"{to.Name}: no email or phone on file" : $"{to.Name}: no email, call {to.Phone}" );
			else Emails.Add( new( kind, to, values, [ .. details, N.LinkRow( kind, NotificationLetter.Link( WeekStrip.Path( site.Code, date, DateOnly.MinValue ) ) ) ] ) );
		}
	}

	/// <summary>A reservation or private lesson made or changed: added players get Confirmed, players taken off get Cancelled, and the rest get Changed when anything they'd notice changed.</summary>
	/// <param name="byClosure">A closure made the change: Changed shows the Closure row.</param>
	private static void Saved( Letters outbox, Snapshot? before, Snapshot after, string? by, bool byClosure, string? reason )
	{
		if ( KindsFor( after.Type ) is not { } kinds ) return;

		if ( Over( outbox, after ) && ( before is null || Over( outbox, before ) ) )
		{
			if ( !byClosure ) outbox.Unsent.Add( $"The {kinds.Noun} has already ended." );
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
			foreach ( var player in stayed ) Changed( outbox, kinds, before, after, player, gone, byClosure, reason );
		}

		foreach ( var player in added ) Confirmed( outbox, kinds, after, player );
		foreach ( var player in gone ) Cancelled( outbox, kinds, before, player, by );
	}

	/// <summary>A deleted reservation or private lesson: Cancelled to each player, with the Closure row when a closure removed it.</summary>
	private static void Deleted( Letters outbox, Snapshot booking, string? reason, bool byClosure, string? by )
	{
		if ( KindsFor( booking.Type ) is not { } kinds || Over( outbox, booking ) ) return;

		foreach ( var player in booking.Players )
		{
			Cancelled( outbox, kinds, booking, player, by, byClosure, reason );
		}
	}

	/// <summary>Added members get Spot Reserved before the class starts and Thanks once it has; members taken off before it starts get Spot Cancelled.</summary>
	private static void Attendance( Letters outbox, Snapshot before, Snapshot after )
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

	private static void DropIn( Letters outbox, NotificationKind kind, Snapshot snapshot, Person player ) =>
		outbox.Add( kind, player, Values( outbox.Site, snapshot ), [ new( "Date", LongYear( snapshot.Date ) ), new( "Class Time", Range( snapshot.Start, snapshot.End ) ) ], snapshot.Date );

	private static void Confirmed( Letters outbox, Kinds kinds, Snapshot booking, Person player )
	{
		var values = Values( outbox.Site, booking );
		outbox.Add( kinds.Confirmed, player, values,
			[ new( "Date", LongYear( booking.Date ) ), new( "Time", values[ N.Time ]! ), new( "Court", CourtLine( outbox.Site, booking ) ), .. Instructor( booking ), new( "Participants", Participants( booking, player ) ) ], booking.Date );
	}

	/// <param name="byClosure">A closure made the change: the Closure row follows the new values.</param>
	private static void Changed( Letters outbox, Kinds kinds, Snapshot before, Snapshot after, Person player, IReadOnlyList<Person> gone, bool byClosure = false, string? reason = null )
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
	private static void Cancelled( Letters outbox, Kinds kinds, Snapshot booking, Person player, string? by, bool byClosure = false, string? reason = null ) =>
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

	private static bool Over( Letters outbox, Snapshot booking ) => booking.Date.ToDateTime( Time( booking.End ) ) <= outbox.Now;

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
