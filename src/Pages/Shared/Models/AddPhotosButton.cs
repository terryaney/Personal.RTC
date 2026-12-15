namespace Rtc.Web.Pages.Shared;

/// <summary>Add Photos, for staff who edit content while an event runs: opens the occurrence's admin gallery, or Add a Club Photo with it picked on touch-first devices.</summary>
public sealed record AddPhotosButton( int EventId, int OccurrenceId, string Label = "Add Photos" );
