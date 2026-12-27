using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Rtc.Web.Pages.Admin.Employees;

namespace Rtc.Web.Pages.Admin.Accounting;

/// <summary>Private lessons as teaching rows, read from bookings that have ended.</summary>
public sealed class PrivateLessons( RtcDbContext db, IOptionsMonitor<RtcOptions> options )
{
	public const string Name = "Private Lesson";

	/// <summary>Stands in for the email on a lesson with no instructor.</summary>
	private const string NoOne = "no-instructor";

	/// <returns>Unsaved rows (<c>Id</c> 0) for the lessons accounting hasn't processed.</returns>
	public async Task<IReadOnlyList<TeachingEntry>> UnprocessedAsync( DateOnly first, DateOnly last, DateTime now ) =>
		await ReadAsync( db.Bookings.Where( b => b.Date >= first && b.Date <= last ), now );

	/// <returns>Null when the lesson is processed, hasn't ended, or is gone.</returns>
	public async Task<TeachingEntry?> UnprocessedAsync( int bookingId, DateTime now ) =>
		( await ReadAsync( db.Bookings.Where( b => b.Id == bookingId ), now ) ).SingleOrDefault();

	private async Task<IReadOnlyList<TeachingEntry>> ReadAsync( IQueryable<Booking> bookings, DateTime now )
	{
		var (today, time) = ( DateOnly.FromDateTime( now ), TimeOnly.FromDateTime( now ) );
		// A lesson moved inside for rain is listed by its indoor booking alone.
		var lessons = await bookings.AsNoTracking()
			.Include( b => b.Site )
			.Include( b => b.Segments ).ThenInclude( s => s.Court )
			.Include( b => b.Players ).ThenInclude( p => p.Member )
			.AsSplitQuery()
			.Where( b => b.Type == BookingType.PrivateLesson && !b.MovedInside && ( b.Date < today || b.Date == today && b.End <= time ) )
			.Where( b => !db.TeachingEntries.Any( t => t.BookingId == b.Id && t.Kind == TeachingKind.Private ) )
			.ToListAsync();
		if ( lessons.Count == 0 ) return [];

		var slugs = ( await db.Pros.AsNoTracking().Select( p => new { p.Name, p.Slug } ).ToListAsync() )
			.DistinctBy( p => p.Name.Trim(), StringComparer.OrdinalIgnoreCase ).ToDictionary( p => p.Name.Trim(), p => p.Slug, StringComparer.OrdinalIgnoreCase );

		return [ .. lessons.Select( lesson =>
		{
			var (key, name) = Who( lesson.Instructor?.Trim() ?? "", slugs );
			var minutes = TeachingLog.Length( lesson );
			return new TeachingEntry
			{
				Kind = TeachingKind.Private,
				BookingId = lesson.Id,
				StaffEmail = key,
				StaffName = name,
				ClassName = Name,
				Players = TeachingLog.Players( lesson ),
				Courts = TeachingLog.Courts( lesson ),
				Date = lesson.Date,
				Start = lesson.Start,
				Minutes = minutes,
				ClassMinutes = minutes
			};
		} ) ];
	}

	/// <returns>The pro's staff sign-in, else the pro's slug, else the instructor as typed.</returns>
	private (string Key, string Name) Who( string instructor, Dictionary<string, string> slugs )
	{
		if ( instructor == "" ) return ( NoOne, "No Instructor" );
		if ( !slugs.TryGetValue( instructor, out var slug ) ) return ( instructor, instructor );

		var staff = options.CurrentValue.Staff.FirstOrDefault( s => !s.Shared && string.Equals( s.Pro?.Trim(), slug, StringComparison.OrdinalIgnoreCase ) );
		return staff is null ? ( slug, instructor ) : ( staff.Email, staff.Name );
	}
}
