using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Infrastructure;

/// <summary>The booking emails staff word on Notifications: what each is for, its default wording, and the value tokens its text can use.</summary>
public static class NotificationTexts
{
	/// <param name="Title">The name on Notifications' Booking Confirmations table.</param>
	/// <param name="When">When it's sent, under its name.</param>
	/// <param name="Sample">The details table of its preview.</param>
	public sealed record Info( NotificationKind Kind, string Title, string When, IReadOnlyList<NotificationLetter.Detail> Sample );

	public const string Court = "Court";
	public const string Date = "Date";
	public const string Time = "Time";
	public const string Site = "Site";
	public const string Program = "Program";
	public const string Reason = "Reason";
	public const string Instructor = "Instructor";

	/// <summary>Every token, with its label and a sample value for previews.</summary>
	public static readonly IReadOnlyList<(string Name, string Label, string Sample)> Tokens =
	[
		( Court, "Court, with its site", "Indoor Court 4" ),
		( Date, "Day of the booking", "Tuesday, December 15" ),
		( Time, "Booking time", "4:00pm-5:30pm" ),
		( Site, "Site, for \"the Indoor desk\"", "Indoor" ),
		( Program, "Drop-in class name", "Live Ball Games" ),
		( Reason, "Closure reason", "Court maintenance" ),
		( Instructor, "Private lesson's pro", "Dang Lee" )
	];

	private static readonly NotificationLetter.Detail sampleDate = new( "Date", "Tuesday, December 15, 2026" );
	private static readonly NotificationLetter.Detail sampleCourt = new( "Court", "Indoor Court 4 with Ball Machine" );
	private static readonly NotificationLetter.Detail sampleClosure = new( "Closure", "Court maintenance", Changed: true );
	private static readonly NotificationLetter.Detail sampleInstructor = new( "Instructor", "Dang Lee" );
	private static readonly NotificationLetter.Detail sampleParticipants = new( "Participants", "Morgan Reed, Pat Quinlan, Sam Lee" );

	public static readonly IReadOnlyList<Info> All =
	[
		new( NotificationKind.ReservationConfirmed, "Court Reservation Confirmed", "Sent to each player when a reservation is made, or when they're added to one.",
			[ sampleDate, new( "Time", "4:00pm-5:30pm" ), sampleCourt, sampleParticipants ] ),
		new( NotificationKind.ReservationChanged, "Court Reservation Changed", "Sent to the players still on a reservation when its date, time, courts, ball machine or players change, or a closure shortens it or takes one of its courts.",
			[ sampleDate, new( "Original Time", "4:00pm-5:30pm" ), new( "Original Court", "Indoor Court 3" ), new( "New Time", "5:00pm-6:30pm", Changed: true ), new( "New Court", "Indoor Court 4", Changed: true ), new( "Participants", "Morgan Reed, Pat Quinlan", Changed: true ), new( "Left Reservation", "Sam Lee", Changed: true ) ] ),
		new( NotificationKind.ReservationCancelled, "Court Reservation Cancelled", "Sent to each player when a member cancels, staff delete or a closure covers a reservation, and to a player taken off one.",
			[ sampleDate, new( "Original Time", "4:00pm-5:30pm" ), new( "Court", "Indoor Court 4" ), new( "Cancelled By", "Morgan Reed" ) ] ),
		new( NotificationKind.LessonConfirmed, "Private Lesson Confirmed", "Sent to each player with an email when a private lesson is booked, or when they're added to one.",
			[ sampleDate, new( "Time", "4:00pm-5:00pm" ), new( "Court", "Indoor Court 4" ), sampleInstructor, new( "Participants", "Morgan Reed, Pat Quinlan" ) ] ),
		new( NotificationKind.LessonChanged, "Private Lesson Changed", "Sent to the players still on a private lesson when its date, time, courts or players change, or a closure shortens it or takes one of its courts.",
			[ sampleDate, new( "Court", "Indoor Court 4" ), new( "Original Time", "4:00pm-5:00pm" ), new( "New Time", "4:00pm-4:30pm", Changed: true ), sampleClosure, sampleInstructor, new( "Participants", "Morgan Reed, Pat Quinlan" ) ] ),
		new( NotificationKind.LessonCancelled, "Private Lesson Cancelled", "Sent to each player when staff delete or a closure covers a private lesson, and to a player taken off one.",
			[ sampleDate, new( "Original Time", "4:00pm-5:00pm" ), new( "Court", "Indoor Court 4" ), sampleInstructor, new( "Cancelled By", "RTC Front Desk" ) ] ),
		new( NotificationKind.DropInReserved, "Drop-In Spot Reserved", "Sent when a member joins a drop-in class online, or staff add them before it starts.",
			[ sampleDate, new( "Class Time", "4:00pm-5:30pm" ) ] ),
		new( NotificationKind.DropInCancelled, "Drop-In Spot Cancelled", "Sent when a member leaves a drop-in class online, or staff take them off before it starts.",
			[ sampleDate, new( "Class Time", "4:00pm-5:30pm" ) ] ),
		new( NotificationKind.DropInThanks, "Drop-In Attendance Thanks", "Sent when staff record a member at a drop-in class after it has started.",
			[ sampleDate, new( "Class Time", "4:00pm-5:30pm" ) ] ),
		new( NotificationKind.Signature, "Confirmation Signature", "The sign-off at the end of every booking confirmation.", [] )
	];

	public static Info For( NotificationKind kind ) => All.Single( i => i.Kind == kind );

	/// <summary>Notifications' table: each divider and its emails, by their short names.</summary>
	public static readonly IReadOnlyList<(string Name, IReadOnlyList<(NotificationKind Kind, string Label)> Emails)> Groups =
	[
		( "Defaults", [ ( NotificationKind.Signature, "Confirmation Signature" ) ] ),
		( "Reservations", [ ( NotificationKind.ReservationConfirmed, "Confirmation" ), ( NotificationKind.ReservationChanged, "Changed" ), ( NotificationKind.ReservationCancelled, "Cancelled" ) ] ),
		( "Private Lessons", [ ( NotificationKind.LessonConfirmed, "Confirmation" ), ( NotificationKind.LessonChanged, "Changed" ), ( NotificationKind.LessonCancelled, "Cancelled" ) ] ),
		( "Drop-In Attendance", [ ( NotificationKind.DropInReserved, "Reserved" ), ( NotificationKind.DropInCancelled, "Cancelled" ), ( NotificationKind.DropInThanks, "Recorded" ) ] )
	];

	/// <returns>The last details row: Court Availability for the booking's day, worded for what the member may want to do there.</returns>
	public static NotificationLetter.Detail LinkRow( NotificationKind kind, string href ) => new( CourtsLabel, kind switch
	{
		NotificationKind.ReservationCancelled => "Make New Reservation",
		_ => "View"
	}, href );

	private const string CourtsLabel = "Court Availability";

	private const string UseLink = "use the Court Availability link above or ";

	private const string LinkOrDesk = $"{UseLink}call the [Site](value) desk";

	/// <returns>The wording a member can act on: only the desk's phone while they can't change bookings online.</returns>
	public static Notification For( RtcOptions options, Notification text ) => options is { CourtAvailability: true, MemberSignIn: true } ? text : new Notification
	{
		Kind = text.Kind,
		Subject = text.Subject,
		Intro = text.Intro.Replace( UseLink, "", StringComparison.OrdinalIgnoreCase ),
		Closing = text.Closing?.Replace( UseLink, "", StringComparison.OrdinalIgnoreCase )
	};

	/// <returns>The details without the Court Availability row while it's turned off, or with it as "View" while members can't sign in to book.</returns>
	public static IReadOnlyList<NotificationLetter.Detail> For( RtcOptions options, IReadOnlyList<NotificationLetter.Detail> details ) =>
		!options.CourtAvailability ? [ .. details.Where( d => d.Label != CourtsLabel ) ]
		: !options.MemberSignIn ? [ .. details.Select( d => d.Label == CourtsLabel ? d with { Value = "View" } : d ) ]
		: details;

	private const string LessonChange = "If you need to change your lesson, please contact [Instructor](value) or call the [Site](value) desk.";

	public static IReadOnlyList<Notification> Defaults() =>
	[
		new() { Kind = NotificationKind.ReservationConfirmed, Subject = "Court Reservation Confirmed", Intro = "We've reserved [Court](value) for you on [Date](value).", Closing = $"If you need to change your reservation, {LinkOrDesk}." },
		new() { Kind = NotificationKind.ReservationChanged, Subject = "Court Reservation Changed", Intro = "Your reservation on [Date](value) has changed. **Please check the details below.**", Closing = $"If you need to change your reservation, {LinkOrDesk}." },
		new() { Kind = NotificationKind.ReservationCancelled, Subject = "Court Reservation Cancelled", Intro = "Your reservation on [Date](value) has been cancelled.", Closing = $"To find another court time, {LinkOrDesk}." },
		new() { Kind = NotificationKind.LessonConfirmed, Subject = "Private Lesson Confirmed", Intro = "Your private lesson with [Instructor](value) is booked on [Court](value) for [Date](value).", Closing = LessonChange },
		new() { Kind = NotificationKind.LessonChanged, Subject = "Private Lesson Changed", Intro = "Your private lesson with [Instructor](value) on [Date](value) has changed. **Please check the details below.**", Closing = LessonChange },
		new() { Kind = NotificationKind.LessonCancelled, Subject = "Private Lesson Cancelled", Intro = "Your private lesson with [Instructor](value) on [Date](value) has been cancelled.", Closing = "Please contact [Instructor](value) to find another time." },
		new() { Kind = NotificationKind.DropInReserved, Subject = "[Program](value) Spot Reserved", Intro = "We look forward to seeing you in [Program](value) on [Date](value).", Closing = "Plan on working hard and having fun!" },
		new() { Kind = NotificationKind.DropInCancelled, Subject = "[Program](value) Spot Cancelled", Intro = "The request to cancel your spot in [Program](value) on [Date](value) has been processed.", Closing = "We hope to see you at another drop-in soon!" },
		new() { Kind = NotificationKind.DropInThanks, Subject = "Thanks for joining [Program](value)", Intro = "It was great having you at [Program](value) on [Date](value).", Closing = "We hope you got a good workout and played a few points worth remembering.  See you at another drop-in soon!" },
		new() { Kind = NotificationKind.Signature, Intro = "See you on court,\nThe RTC Front Desk Staff" }
	];

	/// <returns>Every kind's wording: the saved row, or its default when the database has none.</returns>
	public static async Task<IReadOnlyDictionary<NotificationKind, Notification>> LoadAsync( RtcDbContext db )
	{
		var saved = await db.Notifications.AsNoTracking().ToDictionaryAsync( n => n.Kind );

		return Defaults().ToDictionary( d => d.Kind, d => saved.GetValueOrDefault( d.Kind ) ?? d );
	}

	/// <param name="dashboard">Every Dashboard data value's text by its full name.</param>
	public static IReadOnlyDictionary<string, string?> SampleValues( IReadOnlyDictionary<string, string?> dashboard ) =>
		WithDashboard( Tokens.ToDictionary( t => t.Name, t => (string?)t.Sample ), dashboard );

	/// <returns>A booking's own values, then every Dashboard data value; a booking value wins a name both have.</returns>
	public static IReadOnlyDictionary<string, string?> WithDashboard( IReadOnlyDictionary<string, string?> booking, IReadOnlyDictionary<string, string?> dashboard )
	{
		var all = new Dictionary<string, string?>( dashboard, StringComparer.OrdinalIgnoreCase );

		foreach ( var ( name, value ) in booking )
		{
			all[ name ] = value;
		}

		return all;
	}

	/// <summary>The Data Values pane's group for the booking tokens, which adds their line to its intro.</summary>
	public const string PaneGroup = "Booking Email Values";

	/// <summary>The tokens as the Data Values pane lists them.</summary>
	public static IReadOnlyList<DataValues.Value> PaneValues() =>
		[ .. Tokens.Select( t => new DataValues.Value( t.Name, PaneGroup, t.Label, t.Sample, DataValues.ValueKind.Text, null ) ) ];
}
