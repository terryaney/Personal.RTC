using System.Globalization;
using System.Text.RegularExpressions;
using Rtc.Import.Report;
using Rtc.Import.Source;

namespace Rtc.Import.Tables;

public static partial class SiteImport
{
	public static void Import( RtcSettings source, SeededSites sites, SeededRates rates, RtcDbContext db, ImportReport report )
	{
		var blocks = new[]
		{
			( Name: "Indoor", Site: sites.Indoor, Rates: rates.Indoor, Source: source.Indoor ),
			( Name: "Outdoor", Site: sites.Outdoor, Rates: rates.Outdoor, Source: source.Outdoor )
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
			var courtCost = cells.CourtCost( "MemberCourtCost", facility.MemberCourtCost, block.Rates.Prime is not null );
			( block.Rates.Standard.HourlyCents, block.Rates.Standard.Windows ) = ( courtCost.Rate, courtCost.Windows );
			if ( block.Rates.Prime is { } prime )
			{
				( prime.HourlyCents, prime.Windows ) = ( courtCost.PrimeRate, courtCost.PrimeWindows );
			}
			// Outdoor's guest fee is set from its MembershipDues row, so a missing PublicGuestFee must not clear it.
			site.GuestFeeCents = cells.Cents( "GuestFeeCents", "PublicGuestFee", facility.PublicGuestFee ) ?? site.GuestFeeCents;
			if ( site == sites.Indoor )
			{
				site.BallMachineFeeCents = IndoorBallMachineFeeCents;
				table.Moved( "Old Facilities/Indoor page, Court Time", "$5 for public", "BallMachineFeeCents $5.00; no source key, typed on the old page (Terry, 2026-11-18; on RTC-09)" );
			}
			if ( block.Rates.Pct is { } pct )
			{
				pct.HourlyCents = cells.HourlyRate( "Permanent Court Time (CourtRate)", "PCTCost", facility.PCTCost );
				( pct.AvailableFrom, pct.AvailableUntil, pct.Description ) = cells.PctDates( "PCTDates", facility.PCTDates );
			}
			else if ( facility.PCTCost is not null || facility.PCTDates is not null )
			{
				table.NotParsed( $"{block.Name} PCTCost, PCTDates", facility.PCTCost ?? facility.PCTDates!, "This site has no Permanent Court Time rate; left out" );
			}
			if ( cells.FamilyDayRate( "FamilyDayCost", facility.FamilyDayCost ) is { } familyDay )
			{
				var weekend = block.Rates.Prime?.Windows.FirstOrDefault( w => w.Days.HasFlag( RateDays.Sunday ) );
				var rate = new CourtRate { Site = site, Kind = CourtRateKind.Promotion, Name = "Sunday Is Family Day", Key = "family-day", HourlyCents = familyDay, Sort = 6,
					Windows = [ new RateWindow( RateDays.Sunday, weekend?.From ?? TimeOnly.MinValue, weekend?.Until ?? new TimeOnly( 23, 30 ) ) ],
					Description = "If you're in a club program, your family members can play with you on Sundays at the member rate. Rackets and hoppers of balls are free." };
				db.CourtRates.Add( rate );
				rates.Report.Row( block.Name, rate.Kind, rate.Name, rate.Key, rate.Sort );
			}
			if ( cells.Cents( "Weekday Play Package (CourtRate)", "WeekdayPlayPackageCost", facility.WeekdayPlayPackageCost ) is { } package )
			{
				var rate = new CourtRate
				{
					Site = site, Kind = CourtRateKind.Promotion, Name = "Weekday Play Package", Key = "weekday-play-package",
					HourlyCents = 0, PurchaseCents = package, PriceNote = "per month", AvailableUntil = NotOfferedSince, Sort = 7
				};
				db.CourtRates.Add( rate );
				rates.Report.Row( block.Name, rate.Kind, rate.Name, rate.Key, rate.Sort );
				table.Moved( $"{block.Name} WeekdayPlayPackageCost", facility.WeekdayPlayPackageCost!, $"A promotion: $0 an hour, $99 per month, available until {NotOfferedSince:yyyy-MM-dd} so it shows as expired; not offered now (Terry, 2026-11-17)" );
			}
		}
	}

	private static readonly DateOnly NotOfferedSince = new( 2026, 11, 16 );

	private const int IndoorBallMachineFeeCents = 500;

	private static int SourceKeyCount( Facility f ) =>
		new[]
		{
			f.StartDate, f.RegistrationStart, f.RegistrationEnd, f.MembershipProcessingFee, f.MembershipCancelFee,
			f.MembershipPrepayDiscount, f.MemberCourtCost, f.PublicGuestFee, f.PCTDates, f.PCTCost, f.FamilyDayCost,
			f.WeekdayPlayPackageCost
		}.Count( v => v is not null );

	[GeneratedRegex( @"^or\s+\$\s*(?<amount>\d+(\.\d{2})?)\s*/\s*half\s*hour$", RegexOptions.IgnoreCase )]
	private static partial Regex HalfHourPattern();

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

		/// <summary>"$N/hour or $M/half hour", where M must be N/2: only the hourly rate is stored and the half hour is shown as half.</summary>
		public int? FamilyDayRate( string key, string? value )
		{
			if ( value is null )
			{
				return null;
			}

			var rate = Parse.HourlyRate( Parse.PlainText( value ) );
			var half = rate is null ? null : HalfHourPattern().Match( rate.Value.After );
			var halfCents = half is { Success: true } ? Parse.Cents( "$" + half.Groups[ "amount" ].Value ) : null;
			if ( rate is null || halfCents is null || halfCents * 2 != rate.Value.Cents )
			{
				NotParsed( key, value, "Expected \"$N/hour or $M/half hour\" with M half of N" );
				return null;
			}

			Row( "Sunday Is Family Day (CourtRate)", key, value, rate.Value.Cents );
			return rate.Value.Cents;
		}

		/// <summary>Court Time runs Monday-Friday over its hours; Prime-Time Monday-Friday over its hours, and Saturday-Sunday from Court Time's start to Prime-Time's end when the text says "Saturday & Sunday".</summary>
		public (int? Rate, List<RateWindow> Windows, int? PrimeRate, List<RateWindow> PrimeWindows) CourtCost( string key, string? value, bool hasPrime )
		{
			if ( value is null )
			{
				return ( null, [], null, [] );
			}
			if ( !hasPrime )
			{
				NotParsed( key, value, "This site has no Prime-Time rate to hold the second line" );
				return ( null, [], null, [] );
			}

			var lines = Parse.Lines( value );
			var standard = lines.Length == 2 ? Parse.HourlyRate( lines[ 0 ] ) : null;
			var prime = lines.Length == 2 ? Parse.HourlyRate( lines[ 1 ] ) : null;
			var standardHours = Parse.TimeRange( standard?.After );
			var primeHours = Parse.TimeRange( prime?.After );

			if ( standard is null || prime is null || standardHours is null || primeHours is null || standardHours.Value.End != primeHours.Value.Start )
			{
				NotParsed( key, value, "Expected two \"$N/hour … start-end\" lines, the second starting when the first ends" );
				return ( null, [], null, [] );
			}

			const RateDays weekdays = RateDays.Monday | RateDays.Tuesday | RateDays.Wednesday | RateDays.Thursday | RateDays.Friday;
			List<RateWindow> windows = [ new( weekdays, standardHours.Value.Start, standardHours.Value.End ) ];
			List<RateWindow> primeWindows = [ new( weekdays, primeHours.Value.Start, primeHours.Value.End ) ];
			if ( prime.Value.After.Contains( "Saturday & Sunday", StringComparison.OrdinalIgnoreCase ) )
			{
				primeWindows.Add( new( RateDays.Saturday | RateDays.Sunday, standardHours.Value.Start, primeHours.Value.End ) );
				table.Moved( Where( key ), "All Day Saturday & Sunday", $"Prime-Time window {primeWindows[ 1 ]}: \"all day\" taken as Court Time's start to Prime-Time's end (Terry, 2026-11-17)" );
			}

			Row( "Court Time (CourtRate)", key, value, $"{standard.Value.Cents}; {string.Join( "; ", windows )}" );
			Row( "Prime-Time (CourtRate)", key, value, $"{prime.Value.Cents}; {string.Join( "; ", primeWindows )}" );
			return ( standard.Value.Cents, windows, prime.Value.Cents, primeWindows );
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
			Row( "PCT Availability From (CourtRate)", key, value, Format( firstDate.Date ) );
			Row( "PCT Availability Until (CourtRate)", key, value, Format( lastDate.Date ) );
			Row( "PCT Description (CourtRate)", key, value, note );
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
