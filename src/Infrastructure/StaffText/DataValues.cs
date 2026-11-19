using System.Globalization;
using Microsoft.EntityFrameworkCore;

namespace Rtc.Web.Infrastructure;

/// <summary>The values staff text can show by name (<c>{site}.{list}.{row}.{field}</c>), and where texts use them.</summary>
public static class DataValues
{
	/// <summary>The list names a price group's Data Value Key can't take.</summary>
	public static readonly IReadOnlyList<string> ReservedGroupKeys = [ "dues", "rates", "site" ];

	/// <param name="Group">The heading it's listed under, e.g. "Indoor Rates".</param>
	/// <param name="Text">What the text shows; null when blank right now.</param>
	public sealed record Value( string Name, string Group, string Label, string? Text );

	/// <param name="Where">The text that uses it, e.g. "Indoor › Court Time".</param>
	public sealed record Use( string Name, string Where );

	/// <summary>Every value in both sites, in the order the editor lists them.</summary>
	public static async Task<IReadOnlyList<Value>> LoadAsync( RtcDbContext db )
	{
		var sites = await db.Sites.AsNoTracking().OrderBy( s => s.Id ).ToListAsync();
		var dues = await db.MembershipDues.AsNoTracking().Where( d => !d.IsDeleted && d.Key != null ).OrderBy( d => d.Sort ).ToListAsync();
		var rates = await db.CourtRates.AsNoTracking().Where( r => !r.IsDeleted && r.Key != null ).OrderBy( r => r.Sort ).ToListAsync();
		var groups = await db.PriceGroups.AsNoTracking().Where( g => !g.IsDeleted && g.Key != null ).OrderBy( g => g.ServiceId != null ).ThenBy( g => g.Sort ).ToListAsync();
		var groupIds = groups.Select( g => g.Id ).ToList();
		var items = await db.PriceItems.AsNoTracking().Where( i => !i.IsDeleted && i.Key != null && groupIds.Contains( i.PriceGroupId ) ).OrderBy( i => i.Sort ).ToListAsync();
		var values = new List<Value>();

		foreach ( var site in sites )
		{
			var place = SiteLabel( site.Code );
			var heading = $"{place} Site";

			void Add( string name, string label, string? text ) => values.Add( new( $"{site.Code}.site.{name}", heading, label, text ) );

			Add( "guest-fee", "Guest Fee", Money( site.GuestFeeCents ) );
			Add( "ball-machine-fee", "Ball Machine Fee", Money( site.BallMachineFeeCents ) );
			Add( "processing-fee", "Processing Fee", Money( site.MembershipProcessingFeeCents ) );
			Add( "cancel-fee", "Cancellation Fee", Money( site.MembershipCancelFeeCents ) );
			Add( "prepay-discount", "Prepay Discount", site.PrepayDiscountPercent is { } percent ? $"{percent.ToString( "0.##", CultureInfo.InvariantCulture )}%" : null );
			Add( "programs-start", "Programs Start", Date( site.ProgramsStart ) );
			Add( "registration-opens", "Registration Opens", Date( site.RegistrationOpens ) );
			Add( "registration-closes", "Registration Closes", Date( site.RegistrationCloses ) );
			Add( "booking-window", "Public Booking Window", site.BookingWindowDays == 1 ? "1 day" : $"{site.BookingWindowDays} days" );
			Add( "phone", "Phone", site.Phone );

			foreach ( var due in dues.Where( d => d.SiteId == site.Id ) )
			{
				var name = $"{site.Code}.dues.{due.Key}";
				values.Add( new( $"{name}.label", $"{place} Dues", $"{due.Label} · Membership", due.Label ) );
				values.Add( new( $"{name}.price", $"{place} Dues", $"{due.Label} · Price", Money( due.PriceCents ) ) );
				values.Add( new( $"{name}.period", $"{place} Dues", $"{due.Label} · Charged", due.Period == MembershipPeriod.Month ? "per month" : "per season" ) );
			}

			foreach ( var rate in rates.Where( r => r.SiteId == site.Id ) )
			{
				var name = $"{site.Code}.rates.{rate.Key}";
				var group = $"{place} Rates";
				values.Add( new( $"{name}.name", group, $"{rate.Name} · Name", rate.Name ) );
				values.Add( new( $"{name}.hourly", group, $"{rate.Name} · Per Hour", Money( rate.HourlyCents ) ) );
				values.Add( new( $"{name}.purchase", group, $"{rate.Name} · Purchase", Money( rate.PurchaseCents ) ) );
				values.Add( new( $"{name}.price-note", group, $"{rate.Name} · Price Note", rate.PriceNote ) );
				values.Add( new( $"{name}.times", group, $"{rate.Name} · Times", rate.Windows.Count == 0 ? null : string.Join( "; ", rate.Windows ) ) );
				values.Add( new( $"{name}.from", group, $"{rate.Name} · Available From", Date( rate.AvailableFrom ) ) );
				values.Add( new( $"{name}.until", group, $"{rate.Name} · Available Until", Date( rate.AvailableUntil ) ) );
			}

			foreach ( var priceGroup in groups.Where( g => g.SiteId == site.Id ) )
			{
				var name = $"{site.Code}.{priceGroup.Key}";
				var group = $"{place} › {priceGroup.Name}";
				values.Add( new( $"{name}.name", group, "Group Name", priceGroup.Name ) );

				foreach ( var item in items.Where( i => i.PriceGroupId == priceGroup.Id ) )
				{
					values.Add( new( $"{name}.{item.Key}.label", group, $"{item.Label} · Item", item.Label ) );
					values.Add( new( $"{name}.{item.Key}.price", group, $"{item.Label} · Price", Money( item.PriceCents ) ) );
					values.Add( new( $"{name}.{item.Key}.note", group, $"{item.Label} · Note", item.Note ) );
				}
			}
		}

		return values;
	}

	public static Dictionary<string, string?> ByName( IEnumerable<Value> values ) =>
		values.ToDictionary( v => v.Name, v => v.Text, StringComparer.OrdinalIgnoreCase );

	/// <summary>Every token used in a saved text, with the text's name.</summary>
	public static async Task<IReadOnlyList<Use>> LoadUsesAsync( RtcDbContext db )
	{
		var texts = await db.PageTexts.AsNoTracking()
			.Where( t => t.Body != "" )
			.Select( t => new { t.Page, t.BlockKey, t.Body, SiteCode = t.Site == null ? null : t.Site.Code } )
			.ToListAsync();

		return
		[
			.. texts.SelectMany( t => StaffText.TokenNames( t.Body ).Distinct().Select( name => new Use( name,
				$"{( t.SiteCode is null ? "Club" : SiteLabel( t.SiteCode ) )} › {PageBlocks.Find( t.Page, t.BlockKey )?.Title ?? t.BlockKey}"
			) ) )
		];
	}

	/// <returns>The texts using any token under <paramref name="prefix"/>, each named once; empty when the prefix is null.</returns>
	public static IReadOnlyList<string> UsedUnder( IEnumerable<Use> uses, string? prefix ) =>
		prefix is null ? [] : [ .. uses.Where( u => u.Name.StartsWith( prefix, StringComparison.OrdinalIgnoreCase ) ).Select( u => u.Where ).Distinct().Order() ];

	/// <summary>Call before changing the row's Key, so the prefix is the one saved texts use.</summary>
	/// <returns>The start every token of <paramref name="row"/> shares (e.g. <c>indoor.dues.family.</c>); null when it has no tokens.</returns>
	public static async Task<string?> PrefixAsync( RtcDbContext db, object row )
	{
		async Task<string> SiteCodeAsync( int siteId ) => await db.Sites.Where( s => s.Id == siteId ).Select( s => s.Code ).SingleAsync();

		switch ( row )
		{
			case MembershipDue { Key: { } key } due:
				return $"{await SiteCodeAsync( due.SiteId )}.dues.{key}.";
			case CourtRate { Key: { } key } rate:
				return $"{await SiteCodeAsync( rate.SiteId )}.rates.{key}.";
			case PriceGroup { Key: { } key } group:
				return $"{await SiteCodeAsync( group.SiteId )}.{key}.";
			case PriceItem { Key: { } key } item:
				var parent = await db.PriceGroups.Where( g => g.Id == item.PriceGroupId ).Select( g => new { g.Key, g.Site.Code } ).SingleAsync();
				return parent.Key is null ? null : $"{parent.Code}.{parent.Key}.{key}.";
			default:
				return null;
		}
	}

	/// <returns>The sentence a delete confirm adds for a row page text uses, with a leading space; empty when unused.</returns>
	public static string DeleteWarning( IReadOnlyList<string> where ) =>
		where.Count == 0 ? ""
		: where.Count == 1 ? $" It's used in 1 text: {where[ 0 ]}. It'll show nothing in its place until it's restored."
		: $" It's used in {where.Count} texts: {string.Join( ", ", where )}. They'll show nothing in its place until it's restored.";

	private static string SiteLabel( string code ) => CultureInfo.InvariantCulture.TextInfo.ToTitleCase( code );

	/// <returns>"$24", or "$24.50" when there are cents; null when blank.</returns>
	public static string? Money( int? cents ) =>
		cents is not { } c ? null
		: c % 100 == 0 ? ( c / 100 ).ToString( "$#,0", CultureInfo.InvariantCulture )
		: ( c / 100m ).ToString( "$#,0.00", CultureInfo.InvariantCulture );

	private static string? Date( DateOnly? date ) => date?.ToString( "MMMM d, yyyy", CultureInfo.InvariantCulture );
}
