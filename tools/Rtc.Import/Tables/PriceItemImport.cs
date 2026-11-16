using System.Text.RegularExpressions;
using Rtc.Import.Report;
using Rtc.Import.Source;
using Rtc.Web.Data;

namespace Rtc.Import.Tables;

public static partial class PriceItemImport
{
	private const string ServicesGroup = "Stringing Services";
	private const string StringsGroup = "Strings";
	private const string ServiceNote = "Additional, per racquet";

	private static readonly string[] serviceCosts =
		[ "Grommet Sets", "New Grip", "Stringing ONLY", "Stringing ONLY Natural Gut", "Stringing w/purchase of new racquet" ];

	public static void Import( RtcSettings source, SeededSites sites, RtcDbContext db, ImportReport report )
	{
		var indoor = source.Indoor;
		var site = sites.Indoor;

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
				+ services.Count( s => s.Value is not null ) + laborOnly.Count( l => l.Value is not null ),
			"Site", "Sort", "Group", "Label", "Source value", "PriceCents", "Note" );

		var sort = 0;
		void Add( string group, string label, string sourceValue, int? cents, string? note )
		{
			sort++;
			db.PriceItems.Add( new PriceItem { Site = site, Group = group, Label = label, PriceCents = cents, Note = note, Sort = sort } );
			table.Row( "Indoor", sort, group, label, sourceValue, cents, note );
		}

		var costs = new List<(string Group, string Label, string Value, int Cents, string? Note)>();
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
			var group = serviceCosts.Contains( label, StringComparer.OrdinalIgnoreCase ) ? ServicesGroup : StringsGroup;
			costs.Add( ( group, label, item.Value, cents.Value, lines.Length == 2 ? Parse.Note( lines[ 1 ] ) : null ) );
		}

		foreach ( var missing in serviceCosts.Where( s => !costs.Any( c => c.Label.Equals( s, StringComparison.OrdinalIgnoreCase ) ) ) )
		{
			table.NotParsed( "Indoor StringingCosts", missing, $"Expected this row for {ServicesGroup}; not found" );
		}

		foreach ( var cost in costs.Where( c => c.Group == ServicesGroup ) )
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
				Add( ServicesGroup, label, service.Value!, cents, ServiceNote );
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
				Add( ServicesGroup, Parse.PlainText( policy ), policy, null, null );
			}
		}

		foreach ( var cost in costs.Where( c => c.Group == StringsGroup ) )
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

			table.Moved( where, loose.Value!, $"Not imported: same price as PriceItem \"{match.Label}\" ({match.Group})" );
		}
	}

	private static bool SameAmounts( string text, int[] cents ) =>
		AmountInTextPattern().Matches( text ).Select( m => Parse.Cents( m.Value ) ).Order().SequenceEqual( cents.Cast<int?>().Order() );

	[GeneratedRegex( @"\$\d+(\.\d{2})?" )]
	private static partial Regex AmountInTextPattern();
}
