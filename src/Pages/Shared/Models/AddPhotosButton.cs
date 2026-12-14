namespace Rtc.Web.Pages.Shared;

/// <summary>Add Photos, for staff who edit content while an event runs: opens Add a Club Photo with the occurrence's gallery picked.</summary>
public sealed record AddPhotosButton( int OccurrenceId, string Label = "Add Photos" );
