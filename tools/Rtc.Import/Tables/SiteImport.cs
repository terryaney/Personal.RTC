using System.Globalization;
using System.Text.RegularExpressions;
using Rtc.Import.Report;
using Rtc.Import.Source;
using Rtc.Web.Data;

namespace Rtc.Import.Tables;

public static partial class SiteImport
{
	public static void Import( RtcSettings source, SeededSites sites, ImportReport report )
	{
		var blocks = new[]
		{
			( Name: "Indoor", Site: sites.Indoor, Source: source.Indoor ),
			( Name: "Outdoor", Site: sites.Outdoor, Source: source.Outdoor )
		};

		var table = report.Table(
			"Site settings",
			sourceRows: blocks.Sum( b => SourceKeyCount( b.Source ) ),
			"Site", "Column", "Source key", "Source value", "Stored" );

		foreach ( var block in blocks )
		{
			var site = block.Site;
			var facility = block.Source;
			var cells = new Cells( block.Name, table, source.CurrentYear );

			site.ProgramsStart = cells.FirstDate( "ProgramsStart", "StartDate", facility.StartDate );
			site.RegistrationOpens = cells.FirstDate( "RegistrationOpens", "RegistrationStart", facility.RegistrationStart );
			site.RegistrationCloses = cells.FirstDate( "RegistrationCloses", "RegistrationEnd", facility.RegistrationEnd );
			site.MembershipProcessingFeeCents = cells.Cents( "MembershipProcessingFeeCents", "MembershipProcessingFee", facility.MembershipProcessingFee );
			site.MembershipCancelFeeCents = cells.Cents( "MembershipCancelFeeCents", "MembershipCancelFee", facility.MembershipCancelFee );
			site.PrepayDiscountPercent = cells.Percent( "PrepayDiscountPercent", "MembershipPrepayDiscount", facility.MembershipPrepayDiscount );
			( site.CourtRateCents, site.CourtRatePrimeCents, site.PrimeStartsAt ) = cells.CourtCost( "MemberCourtCost", facility.MemberCourtCost );
			// Outdoor's guest fee is set from its MembershipDues row, so a missing PublicGuestFee must not clear it.
			site.GuestFeeCents = cells.Cents( "GuestFeeCents", "PublicGuestFee", facility.PublicGuestFee ) ?? site.GuestFeeCents;
			( site.PctFirstDate, site.PctLastDate, site.PctNote ) = cells.PctDates( "PCTDates", facility.PCTDates );
			site.PctRateCents = cells.HourlyRate( "PctRateCents", "PCTCost", facility.PCTCost );
			site.FamilyDayText = cells.Text( "FamilyDayText", "FamilyDayCost", facility.FamilyDayCost );
			site.WeekdayPlayPackageCents = cells.Cents( "WeekdayPlayPackageCents", "WeekdayPlayPackageCost", facility.WeekdayPlayPackageCost );
		}
	}

	private static int SourceKeyCount( Facility f ) =>
		new[]
		{
			f.StartDate, f.RegistrationStart, f.RegistrationEnd, f.MembershipProcessingFee, f.MembershipCancelFee,
			f.MembershipPrepayDiscount, f.MemberCourtCost, f.PublicGuestFee, f.PCTDates, f.PCTCost, f.FamilyDayCost,
			f.WeekdayPlayPackageCost
		}.Count( v => v is not null );

	[GeneratedRegex( @"^(?<first>\d{1,2}/\d{1,2}/\d{4})\s+thru\s+(?<last>\d{1,2}/\d{1,2}/\d{4})(?<note>.*)$", RegexOptions.IgnoreCase )]
	private static partial Regex PctDatesPattern();

	/// <summary>Parses one source key into one or more Site columns; a null source value means the key isn't on that site and nothing is reported.</summary>
	private sealed class Cells( string siteName, TableReport table, int defaultYear )
	{
		public DateOnly? FirstDate( string column, string key, string? value )
		{
			if ( value is null )
			{
				return null;
			}

			var dates = Parse.Dates( value, defaultYear );
			if ( dates is null || dates.Count == 0 )
			{
				NotParsed( key, value, dates is null ? "A date doesn't exist or doesn't match its weekday" : "No date found" );
				return null;
			}

			var first = dates[ 0 ];
			Row( column, key, value, Format( first.Date ) );
			if ( first.YearGuessed )
			{
				table.Guess( Where( key ), value, $"{column} = {Format( first.Date )} (no year in the text; used {defaultYear})" );
			}
			return first.Date;
		}

		public int? Cents( string column, string key, string? value )
		{
			if ( value is null )
			{
				return null;
			}

			var cents = Parse.Cents( value );
			if ( cents is null )
			{
				NotParsed( key, value, "Not a plain dollar amount" );
				return null;
			}

			Row( column, key, value, cents );
			return cents;
		}

		public decimal? Percent( string column, string key, string? value )
		{
			if ( value is null )
			{
				return null;
			}

			var percent = Parse.Percent( value );
			if ( percent is null )
			{
				NotParsed( key, value, "Not a plain percentage" );
				return null;
			}

			Row( column, key, value, percent );
			return percent;
		}

		public int? HourlyRate( string column, string key, string? value )
		{
			if ( value is null )
			{
				return null;
			}

			var rate = Parse.HourlyRate( value );
			if ( rate is null || rate.Value.After.Length > 0 )
			{
				NotParsed( key, value, "Not a plain \"$N/hour\" rate" );
				return null;
			}

			Row( column, key, value, rate.Value.Cents );
			return rate.Value.Cents;
		}

		public string? Text( string column, string key, string? value )
		{
			if ( value is null )
			{
				return null;
			}

			var text = Parse.PlainText( value );
			Row( column, key, value, text );
			return text;
		}

		public (int? Rate, int? PrimeRate, TimeOnly? PrimeStartsAt) CourtCost( string key, string? value )
		{
			if ( value is null )
			{
				return default;
			}

			var lines = Parse.Lines( value );
			var standard = lines.Length == 2 ? Parse.HourlyRate( lines[ 0 ] ) : null;
			var prime = lines.Length == 2 ? Parse.HourlyRate( lines[ 1 ] ) : null;
			var standardHours = Parse.TimeRange( standard?.After );
			var primeHours = Parse.TimeRange( prime?.After );

			if ( standard is null || prime is null || standardHours is null || primeHours is null || standardHours.Value.End != primeHours.Value.Start )
			{
				NotParsed( key, value, "Expected two \"$N/hour … start-end\" lines, the second starting when the first ends" );
				return default;
			}

			var primeStartsAt = standardHours.Value.End;
			Row( "CourtRateCents", key, value, standard.Value.Cents );
			Row( "CourtRatePrimeCents", key, value, prime.Value.Cents );
			Row( "PrimeStartsAt", key, value, primeStartsAt.ToString( "HH:mm", CultureInfo.InvariantCulture ) );
			return ( standard.Value.Cents, prime.Value.Cents, primeStartsAt );
		}

		public (DateOnly? First, DateOnly? Last, string? Note) PctDates( string key, string? value )
		{
			if ( value is null )
			{
				return default;
			}

			var match = PctDatesPattern().Match( Parse.PlainText( value ) );
			var first = match.Success ? Parse.Dates( match.Groups[ "first" ].Value, defaultYear ) : null;
			var last = match.Success ? Parse.Dates( match.Groups[ "last" ].Value, defaultYear ) : null;

			if ( first is not [ var firstDate ] || last is not [ var lastDate ] )
			{
				NotParsed( key, value, "Expected \"M/D/YYYY thru M/D/YYYY\" followed by an optional note" );
				return default;
			}

			var note = Parse.Note( match.Groups[ "note" ].Value );
			Row( "PctFirstDate", key, value, Format( firstDate.Date ) );
			Row( "PctLastDate", key, value, Format( lastDate.Date ) );
			Row( "PctNote", key, value, note );
			return ( firstDate.Date, lastDate.Date, note.Length == 0 ? null : note );
		}

		private void Row( string column, string key, string value, object? stored ) =>
			table.Row( siteName, column, key, value, stored );

		private void NotParsed( string key, string value, string reason ) =>
			table.NotParsed( Where( key ), value, $"{reason}; left empty" );

		private string Where( string key ) => $"{siteName} {key}";

		private static string Format( DateOnly date ) => date.ToString( "yyyy-MM-dd", CultureInfo.InvariantCulture );
	}
}
