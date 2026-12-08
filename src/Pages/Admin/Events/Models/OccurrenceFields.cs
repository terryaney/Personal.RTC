using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Rtc.Web.Pages.Admin.Forms;
using Rtc.Web.Pages.Shared;
using static Rtc.Web.Pages.Admin.Forms.FormValues;

namespace Rtc.Web.Pages.Admin.Events;

/// <summary>One occurrence's fields, posted as <c>Occurrence.*</c> by a one-time event's form and by the occurrence editor; <c>_OccurrenceFields</c> renders them.</summary>
public sealed class OccurrenceInput
{
	public const string LastDateRule = "Enter a date on or after First Day; the same day for a one-day event.";
	public const string DeadlineRule = "Enter a date on or before the last day, or leave it blank.";
	public const string DocumentRule = "Pick a document, or None.";
	public const string EndTimeRule = "Enter a time after Start Time, or leave it blank.";

	[StringLength( 150 ), Rule( "Use 150 characters or fewer, or leave it blank." ), Display( Name = "Title" )]
	public string? Title { get; set; }

	[StringLength( 100 ), Rule( "Use 100 characters or fewer, or leave it blank." ), Display( Name = "Who" )]
	public string? Who { get; set; }

	[Required, Rule( "Enter the first day." ), Display( Name = "First Day" )]
	public DateOnly? FirstDate { get; set; }

	[Required, Rule( LastDateRule ), Display( Name = "Last Day" )]
	public DateOnly? LastDate { get; set; }

	[Rule( "Enter a time, or leave it blank." ), Display( Name = "Start Time" )]
	public TimeOnly? StartTime { get; set; }

	[Rule( EndTimeRule ), Display( Name = "End Time" )]
	public TimeOnly? EndTime { get; set; }

	[Rule( DocumentRule ), Display( Name = "Entry Form" )]
	public int? EntryFormDocumentId { get; set; }

	[Rule( DeadlineRule ), Display( Name = "Entry Deadline" )]
	public DateOnly? EntryDeadline { get; set; }

	[StringLength( 150 ), Rule( "Use 150 characters or fewer, or leave it blank." ), Display( Name = "Cost" )]
	public string? CostText { get; set; }

	[Rule( MediaLibrary.PickRule ), Display( Name = "Thumbnail" )]
	public int? ImageId { get; set; }

	/// <summary>Saved on the Thumbnail's photo (<see cref="MediaFile.Focus"/>), not the occurrence.</summary>
	[Rule( CropField.Rule )]
	public int? Crop { get; set; }

	[StringLength( 10000 ), Rule( StaffText.Rule ), Display( Name = "Text" )]
	public string? Body { get; set; }

	[StringLength( 4000 ), Rule( StaffText.Rule ), Display( Name = "Closing Summary" )]
	public string? ClosingSummary { get; set; }

	public static OccurrenceInput From( EventOccurrence occurrence ) => new()
	{
		Title = occurrence.Title,
		Who = occurrence.Who,
		FirstDate = occurrence.FirstDate,
		LastDate = occurrence.LastDate,
		StartTime = occurrence.StartTime,
		EndTime = occurrence.EndTime,
		EntryFormDocumentId = occurrence.EntryFormDocumentId,
		EntryDeadline = occurrence.EntryDeadline,
		CostText = occurrence.CostText,
		ImageId = occurrence.ImageId,
		Body = occurrence.Body,
		ClosingSummary = occurrence.ClosingSummary
	};

	public void ApplyTo( EventOccurrence occurrence )
	{
		occurrence.Title = Text( Title );
		occurrence.Who = Text( Who );
		occurrence.FirstDate = FirstDate;
		occurrence.LastDate = LastDate;
		occurrence.StartTime = StartTime;
		occurrence.EndTime = EndTime;
		occurrence.EntryFormDocumentId = EntryFormDocumentId;
		occurrence.EntryDeadline = EntryDeadline;
		occurrence.CostText = Text( CostText );
		occurrence.ImageId = ImageId;
		occurrence.Body = Text( Body );
		occurrence.ClosingSummary = Text( ClosingSummary );
	}

	/// <summary>The Thumbnail picker, opening on the occurrence's own images; it has no Upload New, since they're added to its gallery.</summary>
	/// <param name="occurrenceId">The saved occurrence; null when adding.</param>
	public Task<ImagePicker> ThumbnailPickerAsync( MediaLibrary media, int? occurrenceId ) =>
		ImagePicker.LoadAsync(
			media, $"{OccurrenceForm.Prefix}.{nameof( ImageId )}", ImageId,
			occurrenceId is { } id ? MediaLibrary.EventFilter( id ) : MediaLibrary.AllFilter, uploadFolder: null, half: true
		);

	/// <summary>The Entry Form picker, with Update Form and Upload New.</summary>
	/// <param name="occurrenceId">The saved occurrence; null when adding.</param>
	public Task<DocumentPicker> EntryFormPickerAsync( RtcDbContext db, IUrlHelper url, int? occurrenceId ) =>
		DocumentPicker.LoadAsync(
			db, url, $"{OccurrenceForm.Prefix}.{nameof( EntryFormDocumentId )}", EntryFormDocumentId, "Update Form",
			occurrenceId is { } id ? Media.DocumentUses.OccurrenceKey( id ) : null
		);

	/// <summary>Adds the rules the attributes can't check to <paramref name="modelState"/> under <c>Occurrence.*</c>.</summary>
	public async Task ValidateAsync( ModelStateDictionary modelState, OccurrenceForm form, MediaLibrary media )
	{
		void AddError( string property, string message ) => modelState.AddModelError( $"{OccurrenceForm.Prefix}.{property}", message );

		if ( form.Preview.Blocks )
		{
			AddError( nameof( Body ), StaffText.Rule );
		}

		if ( form.SummaryPreview.Blocks )
		{
			AddError( nameof( ClosingSummary ), StaffText.Rule );
		}

		if ( FirstDate > LastDate )
		{
			AddError( nameof( LastDate ), LastDateRule );
		}

		if ( EndTime is { } end && ( StartTime is not { } start || end <= start ) )
		{
			AddError( nameof( EndTime ), EndTimeRule );
		}

		if ( EntryDeadline > ( LastDate ?? FirstDate ) )
		{
			AddError( nameof( EntryDeadline ), DeadlineRule );
		}

		if ( EntryFormDocumentId is { } documentId && !form.EntryForm.Has( documentId ) )
		{
			AddError( nameof( EntryFormDocumentId ), DocumentRule );
		}

		if ( ImageId is { } image && !await media.ExistsAsync( image ) )
		{
			AddError( nameof( ImageId ), MediaLibrary.PickRule );
		}

		if ( !PhotoFocus.IsStep( Crop ) )
		{
			AddError( nameof( Crop ), CropField.Rule );
		}
	}

	public CropField CropFor( ImagePicker thumbnail ) => CropField.For( $"{OccurrenceForm.Prefix}.{nameof( Crop )}", thumbnail.Picked, Crop, thumbnail.Name );
}

/// <summary>What <c>_OccurrenceFields</c> needs besides the fields, passed in <c>ViewData[ ViewDataKey ]</c>.</summary>
/// <param name="Overrides">The recurring event whose Title and Who the occurrence can replace; null (a one-time event) hides those fields.</param>
public sealed record OccurrenceForm( DocumentPicker EntryForm, ImagePicker Thumbnail, StaffText.Result Preview, StaffText.Result SummaryPreview, Event? Overrides = null )
{
	public const string ViewDataKey = "OccurrenceForm";

	/// <summary>The property name both pages bind the fields to, so they post the same names.</summary>
	public const string Prefix = "Occurrence";

	public sealed record Option( int Id, string Text );
}
