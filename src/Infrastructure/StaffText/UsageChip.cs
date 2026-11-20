namespace Rtc.Web.Infrastructure;

/// <summary>The "Used in N Locations" chip after a field's label, and the modal it opens.</summary>
/// <param name="Id">Unique on the page; names the modal.</param>
/// <param name="ForKey">A Data Value Key, which can't change while it's used; otherwise a value.</param>
public sealed record UsageChip( string Id, IReadOnlyList<DataValues.UseLocation> Where, bool ForKey )
{
	public static UsageChip Key( IReadOnlyList<DataValues.UseLocation> where ) => new( "key", where, true );

	/// <param name="names">The field's full value names (one ending in a dot covers every name under it); empty when its row has no key, so nothing can use it.</param>
	public static UsageChip Value( string id, IEnumerable<DataValues.Use> uses, IReadOnlyCollection<string> names ) =>
		new( id, names.Count == 0 ? [] : DataValues.UsedIn( uses, names ), false );
}
