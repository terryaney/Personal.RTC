using System.Text.RegularExpressions;
using Rtc.Import.Report;
using Rtc.Import.Source;

namespace Rtc.Import.Tables;

public static partial class PriceItemImport
{
	private const string ServiceNote = "Additional, per racquet";

	private static readonly string[] serviceCosts =
		[ "Grommet Sets", "New Grip", "Stringing ONLY", "Stringing ONLY Natural Gut", "Stringing w/purchase of new racquet" ];

	public static void Import( RtcSettings source, SeededPriceGroups groups, RtcDbContext db, ImportReport report )
	{
		var indoor = source.Indoor;

		var services = new[]
		{
			( Key: "RushStringing(48hours)", Value: indoor.RushStringing, Policy: "Rush Order Overnight Stringing" ),
			( Key: "ExpressStringing(24hours)", Value: indoor.ExpressStringing, Policy: "Express Stringing" ),
			( Key: "SameDayStringing(inbefore2pm,doneby9pm)", Value: indoor.SameDayStringing, Policy: "Same Day Stringing" )
		};
		var laborOnly = new[]
		{
			( Key: "LaborOnlyStringingCost", Value: indoor.LaborOnlyStringingCost, CostLabel: "Stringing ONLY" ),
			( Key: "LaborOnlyStringingCostForNaturalGut", Value: indoor.LaborOnlyStringingCostForNaturalGut, CostLabel: "Stringing ONLY Natural Gut" )
		};
		const string laborOnlyPolicy = "Provide your own string";

		var table = report.Table(
			"PriceItem",
			sourceRows: indoor.StringingPolicies.Length + indoor.StringingCosts.Length
				+ services.Count( s => s.Value is not null ) + laborOnly.Count( l => l.Value is not null )
				+ source.Privates.Cost.Length + source.Parties.Cost.Length + source.Birthdays.Cost.Length,
			"Site", "PriceGroup", "Sort", "Label", "Source value", "PriceCents", "Note" );

		var sorts = new Dictionary<PriceGroup, int>();
		void Add( PriceGroup group, string label, string sourceValue, int? cents, string? note )
		{
			var sort = sorts[ group ] = sorts.GetValueOrDefault( group ) + 1;
			db.PriceItems.Add( new PriceItem { PriceGroup = group, Label = label, Key = group == groups.PrivateLessons ? LessonPrices.Key( label ) : null, PriceCents = cents, Note = note, Sort = sort } );
			table.Row( "Indoor", group.Name, sort, label, sourceValue, cents, note );
		}

		var costs = new List<(PriceGroup Group, string Label, string Value, int Cents, string? Note)>();
		foreach ( var item in indoor.StringingCosts )
		{
			var where = $"Indoor StringingCosts \"{item.Key}\"";
			var cents = Parse.Cents( item.Value );
			var lines = Parse.Lines( item.Key );

			if ( cents is null || lines.Length > 2 )
			{
				table.NotParsed( where, item.Value, cents is null ? "Not a plain dollar amount; row skipped" : "More than one line break in the label; row skipped" );
				continue;
			}

			var label = Parse.PlainText( lines[ 0 ] );
			var group = serviceCosts.Contains( label, StringComparer.OrdinalIgnoreCase ) ? groups.StringingServices : groups.Strings;
			costs.Add( ( group, label, item.Value, cents.Value, lines.Length == 2 ? Parse.Note( lines[ 1 ] ) : null ) );
		}

		foreach ( var missing in serviceCosts.Where( s => !costs.Any( c => c.Label.Equals( s, StringComparison.OrdinalIgnoreCase ) ) ) )
		{
			table.NotParsed( "Indoor StringingCosts", missing, $"Expected this row for {groups.StringingServices.Name}; not found" );
		}

		foreach ( var cost in costs.Where( c => c.Group == groups.StringingServices ) )
		{
			Add( cost.Group, cost.Label, cost.Value, cost.Cents, cost.Note );
		}

		for ( var i = 0; i < indoor.StringingPolicies.Length; i++ )
		{
			var policy = indoor.StringingPolicies[ i ];
			var where = $"Indoor StringingPolicies[{i}]";
			var service = services.FirstOrDefault( s => policy.StartsWith( s.Policy, StringComparison.OrdinalIgnoreCase ) );

			if ( service.Key is not null )
			{
				var cents = Parse.Cents( service.Value );
				var colon = policy.IndexOf( ':' );
				if ( cents is null || colon < 0 || !SameAmounts( policy, [ cents.Value ] ) )
				{
					table.NotParsed( $"Indoor {service.Key}", service.Value ?? "", $"Missing, not a plain dollar amount, or {where} \"{policy}\" has no ':' or a different amount; row skipped" );
					continue;
				}

				var label = Parse.PlainText( policy[ ..colon ] );
				table.Moved( where, policy, $"Dropped: the wording before ':' is the Label of PriceItem \"{label}\", its price is {service.Key}" );
				Add( groups.StringingServices, label, service.Value!, cents, ServiceNote );
			}
			else if ( policy.StartsWith( laborOnlyPolicy, StringComparison.OrdinalIgnoreCase ) )
			{
				var amounts = laborOnly.Select( l => Parse.Cents( l.Value ) ).OfType<int>().ToArray();
				if ( amounts.Length != laborOnly.Length || !SameAmounts( policy, amounts ) )
				{
					table.NotParsed( where, policy, "Its amounts don't match LaborOnlyStringingCost and LaborOnlyStringingCostForNaturalGut; not imported" );
					continue;
				}

				table.Moved( where, policy, "Dropped: repeats LaborOnlyStringingCost and LaborOnlyStringingCostForNaturalGut" );
			}
			else
			{
				var note = Parse.PlainText( policy );
				groups.Strings.Body = groups.Strings.Body is null ? note : $"{groups.Strings.Body}\n\n{note}";
				table.Moved( where, policy, $"The {groups.Strings.Name} group's Body, its note under the items (Terry, 2026-11-26)" );
			}
		}

		foreach ( var cost in costs.Where( c => c.Group == groups.Strings ).OrderBy( c => c.Label, StringComparer.OrdinalIgnoreCase ) )
		{
			Add( cost.Group, cost.Label, cost.Value, cost.Cents, cost.Note );
		}

		foreach ( var loose in laborOnly.Where( l => l.Value is not null ) )
		{
			var where = $"Indoor {loose.Key}";
			var cents = Parse.Cents( loose.Value );
			var match = costs.FirstOrDefault( c => c.Label.Equals( loose.CostLabel, StringComparison.OrdinalIgnoreCase ) );

			if ( cents is null || match.Label is null || match.Cents != cents )
			{
				table.NotParsed( where, loose.Value!, $"Expected the same price as PriceItem \"{loose.CostLabel}\"; not imported" );
				continue;
			}

			table.Moved( where, loose.Value!, $"Not imported: same price as PriceItem \"{match.Label}\" ({match.Group.Name})" );
		}

		for ( var i = 0; i < source.Privates.Cost.Length; i++ )
		{
			var line = source.Privates.Cost[ i ];
			var match = LessonCostPattern().Match( line );
			if ( !match.Success )
			{
				table.NotParsed( $"Privates Cost[{i}]", line, "Not \"$N/hr or $N/30 minutes for Who\"; not imported" );
				continue;
			}

			var who = match.Groups[ "who" ].Value;
			Add( groups.PrivateLessons, $"{who}, 1 hour", line, Parse.Cents( match.Groups[ "hour" ].Value ), null );
			Add( groups.PrivateLessons, $"{who}, 30 minutes", line, Parse.Cents( match.Groups[ "half" ].Value ), null );
		}

		for ( var i = 0; i < source.Parties.Cost.Length; i++ )
		{
			table.NotParsed( $"Parties Cost[{i}]", source.Parties.Cost[ i ], "Parties has an approved text-only row; map this line before importing it" );
		}
		Add( groups.Parties, PartiesRentalLabel, "(none; approved by Terry, 2026-11-16)", null, PartiesRentalNote );

		for ( var i = 0; i < source.Birthdays.Cost.Length; i++ )
		{
			var line = source.Birthdays.Cost[ i ];
			var match = PartyCostPattern().Match( line );
			if ( !match.Success )
			{
				table.NotParsed( $"Birthdays Cost[{i}]", line, "Not \"$N for who\"; not imported" );
				continue;
			}

			Add( groups.BirthdayParties, match.Groups[ "label" ].Value, line, Parse.Cents( match.Groups[ "amount" ].Value ), null );
		}
	}

	private const string PartiesRentalLabel = "Site rental";
	private const string PartiesRentalNote = "Call for details";

	[GeneratedRegex( @"^\s*\$(?<hour>\d+(\.\d{2})?)/hr or \$(?<half>\d+(\.\d{2})?)/30 minutes for (?<who>\S.*?)\s*$" )]
	private static partial Regex LessonCostPattern();

	[GeneratedRegex( @"^\s*\$(?<amount>\d+(\.\d{2})?) for (?<label>\S.*?)\s*$" )]
	private static partial Regex PartyCostPattern();

	private static bool SameAmounts( string text, int[] cents ) =>
		AmountInTextPattern().Matches( text ).Select( m => Parse.Cents( m.Value ) ).Order().SequenceEqual( cents.Cast<int?>().Order() );

	[GeneratedRegex( @"\$\d+(\.\d{2})?" )]
	private static partial Regex AmountInTextPattern();
}
