using System.Globalization;
using Rtc.Web.Pages.Shared;

namespace Rtc.Web.Pages.Programs;

/// <summary>A program page's key-facts strip: Cost, Registration, Membership and Register by Phone, then the group's programs with this one marked (RTC-01).</summary>
public static class KeyFacts
{
	/// <param name="Href">A <c>tel:</c> link, or an app-relative or in-page one; null for plain text.</param>
	/// <param name="Note">A short line under the value; null with none.</param>
	/// <param name="NoteHref">Makes <paramref name="Note"/> a link.</param>
	public sealed record Fact( string Label, string Value, string? Href = null, string? Note = null, string? NoteHref = null );

	/// <param name="GroupName">"Juniors", "Adults", "Seniors".</param>
	/// <param name="OthersTitle">"Also for Juniors", "Also for Adults &amp; Seniors".</param>
	/// <param name="Others">Members' prices, with "/ $28 public" as the note when the public pays more; the page's own program is current.</param>
	public sealed record View( string GroupName, IReadOnlyList<Fact> Facts, string OthersTitle, IReadOnlyList<PriceLine> Others );

	/// <param name="programs">The site's active programs, in menu order.</param>
	public static View For( Site site, SiteProgram program, IReadOnlyList<SiteProgram> programs, DateOnly today )
	{
		var facts = new List<Fact>();

		var cost = ProgramCost.Line( program );
		if ( cost != "" ) facts.Add( new Fact( "Cost", cost ) );

		if ( Registration( site, today ) is { } registration ) facts.Add( new Fact( "Registration", registration ) );

		facts.Add( new Fact( "Membership", program.Membership == ProgramMembership.Required ? "Required" : "Not Required" ) );

		if ( !string.IsNullOrWhiteSpace( site.Phone ) ) facts.Add( new Fact( "Register by Phone", site.Phone, PublicLayout.PhoneHref( site.Phone ) ) );

		var junior = program.Group == ProgramGroup.Junior;

		var others = programs
			.Where( p => !p.Hidden && ( p.Group == ProgramGroup.Junior ) == junior )
			.OrderBy( p => p.Group )
			.ThenBy( p => p.Sort )
			.Select( p => new PriceLine(
				p.MediumName ?? p.Name,
				$"~/{site.Code}/programs/{p.Slug}",
				p.PriceCents is { } cents ? cents == 0 ? "Free" : ProgramCost.Money( cents ) : null,
				p.PriceCents is not null && p.PublicPriceCents is { } pub ? $"/ {ProgramCost.Money( pub )} public" : null,
				p.Id == program.Id
			) );

		return new View(
			program.Group switch { ProgramGroup.Junior => "Juniors", ProgramGroup.Adult => "Adults", _ => "Seniors" },
			facts,
			junior ? "Also for Juniors" : "Also for Adults & Seniors",
			[ .. others ]
		);
	}

	/// <returns>"Opens August 10", "Open Now", "Open Until August 16", "Closed August 16", then "Closed for the Season" a month after it closed (Terry, 2026-11-25); null with no Registration Opens date.</returns>
	public static string? Registration( Site site, DateOnly today )
	{
		if ( site.RegistrationOpens is not { } opens ) return null;
		if ( today < opens ) return $"Opens {Day( opens )}";
		if ( site.RegistrationCloses is not { } closes ) return "Open Now";

		return today > closes.AddMonths( 1 ) ? "Closed for the Season"
			: today > closes ? $"Closed {Day( closes )}"
			: $"Open Until {Day( closes )}";
	}

	private static string Day( DateOnly date ) => date.ToString( "MMMM d", CultureInfo.InvariantCulture );
}
