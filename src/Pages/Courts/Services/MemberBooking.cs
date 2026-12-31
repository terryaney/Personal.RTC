using System.Globalization;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Pages.Courts;

/// <summary>A signed-in member's own reservations and drop-in visits (RTC-04 "Member reservations"): each checks what only staff may skip, then goes through the staff save so the court and ball machine rules are the same.</summary>
public static class MemberBooking
{
	/// <summary>Who is acting: the member's status at the site, their email for <see cref="Booking.CreatedBy"/> and confirmations, and the audit wording.</summary>
	public sealed record Actor( MemberBookings.Status Member, string Email, string Account );

	/// <param name="Problem">Why it didn't change; null once it did.</param>
	/// <param name="Message">"You're on the list for Cardio Tennis, 9am-10am, Sunday, December 13."</param>
	public sealed record Attended( string? Problem, string? Message );

	public const int CancelGraceMinutes = 60;
	public const int CancelFreeHours = 24;
	public const string CancelReason = "Cancelled by the member.";

	/// <returns>The member dialog's day, or their own upcoming reservation to change; null when the booking isn't theirs to change or the day is outside the booking window.</returns>
	public static async Task<BookingDialog.View?> DialogAsync( RtcDbContext db, Site site, MemberBookings.Status member, DateOnly date, int? bookingId, DateTime now )
	{
		var self = await SelfAsync( db, site, member );

		if ( bookingId is { } id )
		{
			var booking = await BookingParts.WithParts( db ).Include( b => b.SiteProgram ).AsNoTracking().SingleOrDefaultAsync( b => b.Id == id && b.SiteId == site.Id );
			if ( booking is null || !Owns( booking, member, now ) ) return null;

			var view = await BookingDialog.LoadAsync( db, site, booking.Date, now, booking.Id, [ .. booking.Players.Select( p => p.CourtRateId ).OfType<int>() ], member: true );
			var editing = await BookingDialog.EditingOfAsync( db, site, booking );
			var rates = await RatesAsync( db, site );
			var noCharge = rates.Where( r => r.Kind == CourtRateKind.NoCharge ).Select( r => r.Id ).ToHashSet();
			var shown = rates.Count == 0 ? null : DefaultRate( rates, false, booking.Date, booking.Start.Hour * 60 + booking.Start.Minute );

			return view with
			{
				Booking = editing with { Notes = null, NeedsConfirm = false, CancelCounts = CancelCounts( OnlineAt( booking ), booking.Date, booking.Start, now ), Players = [ .. editing.Players.Select( p => p.Id == member.MemberId ? p with { Email = null }
					: p with { Email = null, NoCharge = false, RateId = noCharge.Contains( p.RateId ) && shown is not null ? shown.Id : p.RateId } ) ] },
				Self = self,
				Earliest = Earliest( booking.Date, now )
			};
		}

		if ( !InWindow( site, date, now ) ) return null;

		return await BookingDialog.LoadAsync( db, site, date, now, member: true ) with { Self = self, Earliest = Earliest( date, now ) };
	}

	/// <returns>Members with a membership at the site whose first and last name hold every word; names only, none before <see cref="SearchMinimum"/> letters.</returns>
	/// <param name="self">The member searching: only their own No Charge shows.</param>
	public static async Task<IReadOnlyList<BookingDialog.Player>> SearchAsync( RtcDbContext db, Site site, string? query, int self )
	{
		var words = ( query ?? "" ).Split( ' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries );
		if ( string.Concat( words ).Length < SearchMinimum ) return [];

		var members = db.Members.AsNoTracking().Where( m => m.MergedIntoMemberId == null && m.Memberships.Any( s => s.SiteId == site.Id ) );
		foreach ( var word in words )
		{
			var like = $"%{word.Replace( "\\", "\\\\" ).Replace( "%", "\\%" ).Replace( "_", "\\_" )}%";
			members = members.Where( m => EF.Functions.Like( m.FirstName + " " + m.LastName, like, "\\" ) );
		}

		var rows = await members
			.OrderBy( m => m.LastName ).ThenBy( m => m.FirstName )
			.Select( m => new { m.Id, m.FirstName, m.LastName, NoCharge = m.Id == self && m.Memberships.Any( s => s.SiteId == site.Id && s.NoCharge ) } )
			.Take( SearchLimit )
			.ToListAsync();

		return [ .. rows.Select( m => new BookingDialog.Player( m.Id, $"{m.FirstName} {m.LastName}", null, m.NoCharge, false ) ) ];
	}

	public const int SearchMinimum = 2;
	public const int SearchLimit = 20;

	/// <summary>Book or change the member's own reservation: always a Reservation, only site members as players, each at the rate staff would pick unless staff gave a promotion or custom price, and the desk notes kept as staff left them.</summary>
	/// <param name="bcc">Staff blind-copied on the confirmation; blank for none.</param>
	public static async Task<BookingSave.Result> SaveAsync( RtcDbContext db, EmailOutbox email, string? bcc, Site site, BookingSave.Input input, Actor actor, DateTime now )
	{
		var member = actor.Member;
		if ( !member.SiteMember ) return Fail( $"You aren't a member at the {site.Name}. Call the desk to book here.", null );

		Booking? existing = null;
		DateOnly date;

		if ( input.BookingId is { } id )
		{
			existing = await BookingParts.WithParts( db ).AsNoTracking().SingleOrDefaultAsync( b => b.Id == id && b.SiteId == site.Id );
			if ( existing is null ) return Fail( "This reservation was cancelled meanwhile. Close the dialog to see the schedule now.", null );
			if ( !Owns( existing, member, now ) ) return Fail( "You can change only reservations you made, and only before they start.", null );

			date = existing.Date;
		}
		else
		{
			if ( !DateOnly.TryParseExact( input.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date ) || !InWindow( site, date, now ) )
				return Fail( $"Members can book today through {Long( DateOnly.FromDateTime( now ).AddDays( site.BookingWindowDays ) )}.", null );
			if ( await MemberBookings.ActiveAsync( db, site, member.MemberId, now ) >= member.Max )
				return Fail( $"You've already booked your maximum of {member.Max} upcoming reservations at the {site.Name}.", null );
		}

		if ( input.Start < Earliest( date, now ) ) return Fail( "That time has already started. Choose a later start.", "start" );

		var ids = input.Players.Select( p => p.MemberId ).ToList();
		if ( ids.Any( p => p is null ) ) return Fail( "Find each player by name. Only members can be added here; to bring a guest, turn on I Will Bring a Guest.", "players" );

		List<int> playerIds = [ member.MemberId, .. ids.OfType<int>().Where( p => p != member.MemberId ).Distinct() ];
		if ( playerIds.Count == 1 && !input.BallMachine && !input.BringingGuest ) return Fail( NoPartner, "players" );
		var siteMembers = await db.Memberships.AsNoTracking()
			.Where( m => m.SiteId == site.Id && playerIds.Contains( m.MemberId ) && m.Member.MergedIntoMemberId == null )
			.GroupBy( m => m.MemberId )
			.Select( g => new { Id = g.Key, NoCharge = g.Any( m => m.NoCharge ) } )
			.ToDictionaryAsync( m => m.Id, m => m.NoCharge );
		var staffGuests = existing?.Players.Where( p => !p.IsMember ).Select( p => p.MemberId ).ToHashSet() ?? [];
		if ( playerIds.Any( p => !siteMembers.ContainsKey( p ) && !staffGuests.Contains( p ) ) ) return Fail( $"Every player must be a member at the {site.Name}. Find them again, or call the desk.", "players" );

		if ( existing?.Players.FirstOrDefault( p => p.PaidByMemberId is { } payer && !playerIds.Contains( payer ) && playerIds.Contains( p.MemberId ) ) is { } paidFor )
			return Fail( $"{BookingParts.Payer( existing, paidFor )} is paying for a guest on this reservation. Call the desk to take them off.", "players" );

		var rates = await RatesAsync( db, site );
		if ( rates.Count == 0 ) return Fail( "Booking isn't open yet: the club hasn't set its court rates. Call the desk.", null );

		var had = existing?.Players.GroupBy( p => p.MemberId ).ToDictionary( g => g.Key, g => g.First() ) ?? [];
		var standard = DefaultRate( rates, false, date, input.Start );

		var players = playerIds.Select( pid =>
		{
			var before = had.GetValueOrDefault( pid );
			// A promotion or custom price staff gave stays; any other rate follows the start, as staff's dialog does.
			if ( before?.CourtRate is { Kind: CourtRateKind.Promotion or CourtRateKind.Custom } kept )
				return new BookingSave.PlayerInput( pid, null, kept.Id, kept.Kind == CourtRateKind.Custom ? ( before.RateCents / 100m ).ToString( CultureInfo.InvariantCulture ) : null, before.GuestFeeWaived, before.PaidBy?.ToString(), before.PaidByMemberId );

			var rate = siteMembers.GetValueOrDefault( pid ) ? DefaultRate( rates, true, date, input.Start ) : standard;
			return new BookingSave.PlayerInput( pid, null, rate.Id, null, before?.GuestFeeWaived ?? false, before?.PaidBy?.ToString(), before?.PaidByMemberId );
		} ).ToList();

		var save = new BookingSave.Input(
			date.ToString( "yyyy-MM-dd", CultureInfo.InvariantCulture ),
			input.Start,
			input.End,
			nameof( BookingType.Reservation ),
			input.Segments,
			players,
			input.BallMachine,
			null, null, null, null,
			existing?.Notes,
			input.Confirmed,
			existing?.Id,
			MachinePayment: existing?.BallMachinePaidBy?.ToString(),
			BringingGuest: input.BringingGuest
		);

		var result = await BookingSave.SaveAsync( db, email, site, save, actor.Email, now, false, actor.Account, member.MemberId, bcc );
		if ( result.Saved is not { } saved ) return result;

		return result with { Saved = ForMember( saved, member.Name ) };
	}

	/// <summary>A drag of the member's own reservation on the Full Schedule, saved as a change.</summary>
	public static async Task<BookingMove.Result> MoveAsync( RtcDbContext db, EmailOutbox email, string? bcc, Site site, BookingMove.Input input, Actor actor, DateTime now )
	{
		var booking = await db.Bookings.AsNoTracking().SingleOrDefaultAsync( b => b.Id == input.BookingId && b.SiteId == site.Id );
		if ( booking is null ) return new BookingMove.Result( new BookingSave.Problem( "This reservation was cancelled meanwhile. The schedule shows what's booked now.", null ), null, null );
		if ( !Owns( booking, actor.Member, now ) ) return new BookingMove.Result( new BookingSave.Problem( "You can move only reservations you made, and only before they start.", null ), null, null );
		if ( input.Start < Earliest( booking.Date, now ) ) return new BookingMove.Result( new BookingSave.Problem( "That time has already started. Drop it on a later time.", null ), null, null );

		return await BookingMove.MoveAsync( db, email, site, input, actor.Email, now, false, actor.Account, actor.Member.MemberId, bcc );
	}

	/// <summary>Cancels an upcoming reservation the member made or plays on; see <see cref="Member.CanceledReservations"/> for when it counts.</summary>
	public static async Task<BookingSave.Deleted> CancelAsync( RtcDbContext db, EmailOutbox email, string? bcc, Site site, int bookingId, Actor actor, DateTime now )
	{
		var booking = await BookingParts.WithParts( db ).AsNoTracking().SingleOrDefaultAsync( b => b.Id == bookingId && b.SiteId == site.Id );
		if ( booking is null ) return new BookingSave.Deleted( "This reservation was already cancelled. The schedule shows what's booked now.", null );
		var made = Owns( booking, actor.Member, now );
		if ( !made && !Plays( booking, actor.Member, now ) ) return new BookingSave.Deleted( "You can cancel only reservations you made or play on, and only before they start.", null );

		var say = $"{BookingSave.Say( booking )}, {Long( booking.Date )}";
		if ( CancelCounts( OnlineAt( booking ), booking.Date, booking.Start, now ) )
		{
			int[] charged = made ? [ actor.Member.MemberId ] : [ actor.Member.MemberId, booking.CreatedByMemberId!.Value ];
			foreach ( var row in await db.Members.Where( m => charged.Contains( m.Id ) ).ToListAsync() )
				row.CanceledReservations += made ? 1m : 0.5m;
			await db.SaveChangesAsync();
		}
		var deleted = await BookingSave.DeleteAsync( db, site, bookingId, BookingRepeat.Scope.One, actor.Email, now, false, actor.Account, CancelReason, email: email, by: actor.Member.Name, bcc: bcc );
		if ( deleted.Problem is not null ) return deleted;

		return new BookingSave.Deleted( null, $"Cancelled: {say}." );
	}

	/// <summary>Remove Me From Booking: takes the member off an upcoming reservation someone else made that has two other players; never counts.</summary>
	public static async Task<Attended> RemoveMeAsync( RtcDbContext db, EmailOutbox email, string? bcc, Site site, int bookingId, MemberBookings.Status member, string account, DateTime now )
	{
		var booking = await BookingParts.WithParts( db ).SingleOrDefaultAsync( b => b.Id == bookingId && b.SiteId == site.Id );
		if ( booking is null || !Plays( booking, member, now ) ) return new Attended( "This reservation has started, was cancelled, or you aren't on it. The schedule shows what's booked now.", null );
		if ( booking.Players.Count < MemberBookings.GroupPlayers ) return new Attended( "Only you and one other player are on it, so cancel it instead.", null );

		var mine = booking.Players.First( p => p.MemberId == member.MemberId );
		if ( mine.PaidBy is not null ) return new Attended( "You've already paid for this reservation. Call the desk to change it.", null );
		if ( booking.Players.Any( p => p.PaidByMemberId == member.MemberId ) ) return new Attended( "You're paying for a guest on this reservation. Call the desk to change it.", null );

		var before = BookingEmails.Take( booking );
		Remove( db, booking, mine, account, now, RemoveMeReason );

		var outbox = new BookingEmails.Outbox( db, email, site, now, bcc );
		outbox.Saved( booking.Id, before, BookingEmails.Take( booking ), member.Name );
		await using var transaction = await db.Database.BeginTransactionAsync();
		await outbox.HoldAsync();
		await db.SaveChangesAsync();
		await transaction.CommitAsync();

		return new Attended( null, $"You're off {BookingSave.Say( booking )}, {Long( booking.Date )}." );
	}

	/// <summary>I Am Coming: adds the member to an upcoming drop-in class, at the member price, unless it's full.</summary>
	public static async Task<Attended> JoinAsync( RtcDbContext db, EmailOutbox email, string? bcc, Site site, int bookingId, MemberBookings.Status member, string account, DateTime now )
	{
		if ( !member.SiteMember ) return new Attended( $"You aren't a member at the {site.Name}. Call the desk to join this class.", null );

		await using var transaction = await db.Database.BeginTransactionAsync();
		var booking = await DropInAsync( db, site, bookingId );
		if ( booking is null || !MemberBookings.NotStarted( booking.Date, booking.Start, now ) ) return new Attended( "This class has started or was cancelled. The schedule shows what's on now.", null );

		var say = $"{BookingSave.Title( booking )}, {OpenTimes.Range( Minutes( booking.Start ), Minutes( booking.End ) )}, {Long( booking.Date )}";
		if ( booking.Players.Any( p => p.MemberId == member.MemberId ) ) return new Attended( null, $"You're already on the list for {say}." );
		if ( booking.SiteProgram!.MaxDropIns is { } cap && booking.Players.Count >= cap ) return new Attended( "This class just filled up. Call the desk to ask about a spot.", null );

		var before = BookingEmails.Take( booking );
		var joined = new BookingPlayer
		{
			Member = await db.Members.SingleAsync( m => m.Id == member.MemberId ),
			MemberId = member.MemberId,
			Name = member.Name,
			IsMember = true,
			RateCents = booking.SiteProgram.PriceCents ?? 0,
			Sort = booking.Players.Count == 0 ? 1 : booking.Players.Max( p => p.Sort ) + 1,
			MemberAddedAt = now
		};
		booking.Players.Add( joined );
		db.BookingAudits.Add( BookingAudits.DropIn( booking, joined, true, true, account, now ) );

		await DropInEmailAsync( db, email, bcc, site, before, booking, now );
		await db.SaveChangesAsync();
		await transaction.CommitAsync();

		return new Attended( null, $"You're on the list for {say}." );
	}

	/// <summary>I Have to Cancel: takes the member off an upcoming drop-in class; see <see cref="Member.CanceledDropIns"/> for when it counts.</summary>
	public static async Task<Attended> LeaveAsync( RtcDbContext db, EmailOutbox email, string? bcc, Site site, int bookingId, MemberBookings.Status member, string account, DateTime now )
	{
		var booking = await DropInAsync( db, site, bookingId );
		if ( booking is null || !MemberBookings.NotStarted( booking.Date, booking.Start, now ) ) return new Attended( "This class has started or was cancelled. The schedule shows what's on now.", null );

		var say = $"{BookingSave.Title( booking )}, {OpenTimes.Range( Minutes( booking.Start ), Minutes( booking.End ) )}, {Long( booking.Date )}";
		var mine = booking.Players.FirstOrDefault( p => p.MemberId == member.MemberId );
		if ( mine is null ) return new Attended( null, $"You weren't on the list for {say}." );

		if ( mine.PaidBy is not null ) return new Attended( "You've already paid for this class. Call the desk to cancel.", null );
		if ( CancelCounts( mine.MemberAddedAt, booking.Date, booking.Start, now ) )
			await db.Members.Where( m => m.Id == member.MemberId ).ExecuteUpdateAsync( s => s.SetProperty( m => m.CanceledDropIns, m => m.CanceledDropIns + 1 ) );

		var before = BookingEmails.Take( booking );
		booking.Players.Remove( mine );
		db.BookingPlayers.Remove( mine );
		db.BookingAudits.Add( BookingAudits.DropIn( booking, mine, false, true, account, now, LeaveReason ) );
		await using var transaction = await db.Database.BeginTransactionAsync();
		await DropInEmailAsync( db, email, bcc, site, before, booking, now );
		await db.SaveChangesAsync();
		await transaction.CommitAsync();

		return new Attended( null, $"You're off the list for {say}." );
	}

	private static async Task DropInEmailAsync( RtcDbContext db, EmailOutbox email, string? bcc, Site site, BookingEmails.Snapshot before, Booking booking, DateTime now )
	{
		var outbox = new BookingEmails.Outbox( db, email, site, now, bcc );
		outbox.Attendance( booking.Id, before, BookingEmails.Take( booking ) );
		await outbox.HoldAsync();
	}

	private const string NoPartner = "Add another player, use a ball machine, or say you'll bring a guest.";
	public const string LeaveReason = "Left the class online.";
	public const string RemoveMeReason = "Removed themselves online.";

	/// <summary>Takes the player off and adds the audit row.</summary>
	private static void Remove( RtcDbContext db, Booking booking, BookingPlayer player, string account, DateTime now, string reason )
	{
		var before = BookingAudits.Take( booking );
		booking.Players.Remove( player );
		db.BookingPlayers.Remove( player );
		BookingAudits.AddChanged( db, before, booking, account, now, reason );
	}

	/// <returns>The member plays on this reservation, someone else made it, and it hasn't started.</returns>
	private static bool Plays( Booking booking, MemberBookings.Status member, DateTime now ) =>
		booking.CreatedByMemberId != member.MemberId && booking.Type == BookingType.Reservation && booking.Players.Any( p => p.MemberId == member.MemberId ) && MemberBookings.NotStarted( booking.Date, booking.Start, now );

	/// <returns>The member made this reservation and it hasn't started.</returns>
	private static bool Owns( Booking booking, MemberBookings.Status member, DateTime now ) =>
		booking.CreatedByMemberId == member.MemberId && booking.Type == BookingType.Reservation && MemberBookings.NotStarted( booking.Date, booking.Start, now );

	private static bool InWindow( Site site, DateOnly date, DateTime now )
	{
		var today = DateOnly.FromDateTime( now );
		return date >= today && date <= today.AddDays( site.BookingWindowDays );
	}

	/// <returns>The first start a member may pick: the half hour under way today, any time on a later day.</returns>
	private static int Earliest( DateOnly date, DateTime now ) => date == DateOnly.FromDateTime( now ) ? BookingDialog.CurrentSlot( now ) : 0;

	/// <returns>When a member booked it online; null for a reservation staff made.</returns>
	internal static DateTime? OnlineAt( Booking booking ) => booking.CreatedByMemberId is null ? null : booking.CreatedAt;

	/// <param name="made">When it was booked or joined online; null when staff added the member, which never counts.</param>
	internal static bool CancelCounts( DateTime? made, DateOnly date, TimeOnly start, DateTime now ) =>
		made is { } at && date.ToDateTime( start ) - now < TimeSpan.FromHours( CancelFreeHours ) && now - at >= TimeSpan.FromMinutes( CancelGraceMinutes );

	private static Task<Booking?> DropInAsync( RtcDbContext db, Site site, int bookingId ) =>
		BookingParts.WithParts( db ).Include( b => b.SiteProgram )
			.SingleOrDefaultAsync( b => b.Id == bookingId && b.SiteId == site.Id && b.Type == BookingType.Program && !b.MovedInside && b.SiteProgram != null && b.SiteProgram.RecordDropInNames );

	private static async Task<BookingDialog.Player> SelfAsync( RtcDbContext db, Site site, MemberBookings.Status member ) =>
		new( member.MemberId, member.Name, null, await db.Memberships.AnyAsync( m => m.MemberId == member.MemberId && m.SiteId == site.Id && m.NoCharge ), false );

	/// <returns>No Charge for an N/C member; otherwise the first Court Time or Prime-Time rate whose window covers the start; else Court Time; as staff's dialog picks.</returns>
	private static CourtRate DefaultRate( IReadOnlyList<CourtRate> rates, bool noCharge, DateOnly date, int start )
	{
		var day = BookingDialog.DayFlag( date );
		var time = new TimeOnly( start / 60 % 24, start % 60 );

		return ( noCharge ? rates.FirstOrDefault( r => r.Kind == CourtRateKind.NoCharge ) : null )
			?? rates.FirstOrDefault( r => r.Kind is CourtRateKind.Standard or CourtRateKind.Prime && r.Windows.Any( w => w.Days.HasFlag( day ) && w.From <= time && time < w.Until ) )
			?? rates.FirstOrDefault( r => r.Kind == CourtRateKind.Standard )
			?? rates[ 0 ];
	}

	private static Task<List<CourtRate>> RatesAsync( RtcDbContext db, Site site ) =>
		db.CourtRates.AsNoTracking()
			.Where( r => r.SiteId == site.Id && !r.IsDeleted && r.Kind != CourtRateKind.Pct )
			.OrderBy( r => r.Sort )
			.ToListAsync();

	/// <returns>The saved summary as the member sees it: no Desk Notes, and rate and payment only on their own player line.</returns>
	private static BookingSave.Saved ForMember( BookingSave.Saved saved, string name ) => saved with
	{
		Facts = [ .. saved.Facts.Where( f => f.Label is not ( "Desk Notes" or "No Email Sent" ) ).Select( f => f.Label != "Players" ? f
			: f with { Lines = [ .. f.Lines.Select( line => line.StartsWith( $"{name}:", StringComparison.Ordinal ) || line.IndexOf( ": ", StringComparison.Ordinal ) is < 0 ? line : line[ ..line.IndexOf( ": ", StringComparison.Ordinal ) ] ) ] } ) ]
	};

	private static string Long( DateOnly date ) => date.ToString( "dddd, MMMM d", CultureInfo.InvariantCulture );

	private static int Minutes( TimeOnly time ) => time.Hour * 60 + time.Minute;

	private static BookingSave.Result Fail( string message, string? field ) => new( new BookingSave.Problem( message, field ), null, null );
}
