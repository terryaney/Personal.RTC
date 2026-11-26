namespace Rtc.Web.Pages.Events;

/// <summary>The court drawn from above in place of a missing photo (<c>Shared/Public/_EventCourt</c>): green round blue for Outdoor, blue round green for Indoor, faded once past.</summary>
public sealed record EventCourt( bool IsIndoor, bool IsPast );
