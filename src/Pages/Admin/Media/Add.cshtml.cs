using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Rtc.Web.Pages.Admin.Events;

namespace Rtc.Web.Pages.Admin.Media;

/// <summary>Add a Club Photo: photos taken or chosen on a phone, each with its caption, published into today's event gallery or a folder.</summary>
public sealed class AddModel( RtcDbContext db, MediaUploads uploads, TimeProvider time ) : PageModel
{
	public const string Heading = "Add a Club Photo";

	/// <summary>Goes To lists occurrences that ran within this many days before today.</summary>
	public const int RecentDays = 60;

	private const string OccurrencePrefix = "occ:";

	/// <param name="Value">A folder's code, or <c>occ:{id}</c> for an occurrence's gallery.</param>
	/// <param name="Dates">An occurrence's dates under its name; null for a folder.</param>
	/// <param name="Url">The gallery or folder grid the published photos show on.</param>
	/// <param name="DoneName">How the done message names it: "the {event} · {year} gallery", or the folder's name.</param>
	public sealed record Destination( string Value, string Name, string? Dates, bool Today, string Url, string DoneName );

	/// <summary>Goes To's options, the default first: today's occurrences, then the recent ones newest first, then the folders (Miscellaneous first when no event is on today).</summary>
	public IReadOnlyList<Destination> Destinations { get; private set; } = [];

	public bool EventToday => Destinations.Count > 0 && Destinations[ 0 ].Today;

	public static IReadOnlyList<string> Accept => [ .. MediaUploads.Extensions.Select( e => $"image/{( e == "jpg" ? "jpeg" : e )}" ).Distinct() ];

	public async Task OnGetAsync()
	{
		var today = ClubTime.Today( time );
		var since = today.AddDays( -RecentDays );
		var occurrences = await db.EventOccurrences.AsNoTracking().Include( o => o.Event )
			.Where( o => !o.IsDeleted && !o.Event.IsDeleted && o.FirstDate != null && o.FirstDate <= today && ( o.LastDate ?? o.FirstDate ) >= since )
			.ToListAsync();
		var events = occurrences
			.Select( o => ( Occurrence: o, Today: ( o.LastDate ?? o.FirstDate ) >= today ) )
			.OrderByDescending( r => r.Today ).ThenByDescending( r => r.Occurrence.FirstDate ).ThenBy( r => r.Occurrence.Event.Title )
			.Select( r =>
			{
				var name = GalleryModel.Name( r.Occurrence );
				return new Destination( $"{OccurrencePrefix}{r.Occurrence.Id}", name, Dates( r.Occurrence ), r.Today, GalleryModel.UrlFor( Url, r.Occurrence.EventId, r.Occurrence.Id ), $"the {name} gallery" );
			} )
			.ToList();
		var folders = ( await db.MediaFolders.AsNoTracking().OrderBy( f => f.Sort ).ToListAsync() )
			.Select( f => new Destination( f.Code, f.Name, null, false, Url.Page( "/Admin/Media/Index", new { site = AdminSite.Club, show = f.Code } )!, f.Name ) )
			.ToList();

		Destinations = events.FirstOrDefault()?.Today == true
			? [ .. events, .. folders ]
			: [ .. folders.Where( f => f.Value == MediaFolder.MiscCode ), .. events, .. folders.Where( f => f.Value != MediaFolder.MiscCode ) ];
	}

	/// <summary>Publishes one photo of the set with its caption; the page's script sends each on its own.</summary>
	/// <param name="to">A <see cref="Destination.Value"/>.</param>
	/// <returns>The saved file's name, or 400 with the reason it was refused.</returns>
	public async Task<IActionResult> OnPostUploadAsync( IFormFile? file, string? to, string? caption )
	{
		if ( file is null ) return BadRequest( new { message = "Choose a photo to publish." } );
		if ( caption?.Trim().Length > IndexModel.CaptionLength ) return BadRequest( new { message = $"Use {IndexModel.CaptionLength} characters or fewer for the caption." } );

		var by = User.FindFirstValue( ClaimTypes.Email )!;
		MediaUploads.Result result;

		if ( to?.StartsWith( OccurrencePrefix, StringComparison.Ordinal ) == true )
		{
			var id = int.TryParse( to[ OccurrencePrefix.Length.. ], out var n ) ? n : 0;
			var occurrence = await db.EventOccurrences.SingleOrDefaultAsync( o => o.Id == id && !o.IsDeleted && !o.Event.IsDeleted );

			if ( occurrence is null ) return BadRequest( new { message = GoneMessage } );

			result = await uploads.SaveImageAsync( file, occurrence, by, caption );
		}
		else
		{
			var folder = await db.MediaFolders.SingleOrDefaultAsync( f => f.Code == to );

			if ( folder is null ) return BadRequest( new { message = GoneMessage } );

			result = await uploads.SaveImageAsync( file, folder, by, caption );
		}

		return result.Image is null ? BadRequest( new { message = result.Problem } ) : new JsonResult( new { fileName = result.Image.FileName } );
	}

	private const string GoneMessage = "The event picked in Goes To was deleted. Reload the page and pick another.";

	/// <returns>"Jun 19 – Jun 21", or "Jun 19" for a one-day event.</returns>
	private static string Dates( EventOccurrence occurrence )
	{
		var first = occurrence.FirstDate!.Value;
		var last = occurrence.LastDate ?? first;

		return last == first ? $"{first:MMM d}" : $"{first:MMM d} – {last:MMM d}";
	}
}
