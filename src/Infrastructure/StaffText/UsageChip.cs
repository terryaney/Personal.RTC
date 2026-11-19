namespace Rtc.Web.Infrastructure;

/// <summary>The "Used in N Locations" chip after a field's label, and the modal it opens.</summary>
/// <param name="Id">Unique on the page; names the modal.</param>
/// <param name="ForKey">A Data Value Key, which can't change while it's used; otherwise a value.</param>
public sealed record UsageChip( string Id, IReadOnlyList<DataValues.UseLocation> Where, bool ForKey )
{
	public static UsageChip Key( IReadOnlyList<DataValues.UseLocation> where ) => new( "key", where, true );

	/// <param name="name">The value's full name; null when its row has no key, so nothing can use it.</param>
	public static UsageChip Value( string id, IEnumerable<DataValues.Use> uses, string? name ) =>
		new( id, name is null ? [] : DataValues.UsedIn( uses, [ name ] ), false );
}
