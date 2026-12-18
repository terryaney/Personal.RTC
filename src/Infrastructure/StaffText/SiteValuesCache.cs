using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Rtc.Web.Infrastructure;

/// <summary>Every data value, loaded on first use each day and dropped by any database save, so <see cref="SiteValues"/> adds no queries.</summary>
public sealed class SiteValuesCache : SaveChangesInterceptor
{
	private readonly Lock gate = new();
	private Snapshot? snapshot;
	private DateOnly snapshotDay;
	private int version;

	public sealed class Snapshot( IReadOnlyList<DataValues.Value> values )
	{
		private readonly Dictionary<string, DataValues.Value> byName = values.ToDictionary( v => v.Name, StringComparer.OrdinalIgnoreCase );
		private readonly ConcurrentDictionary<string, IReadOnlyDictionary<string, string?>> textsBySite = new( StringComparer.OrdinalIgnoreCase );

		/// <returns>The value named in full, else the one named without its site, read from <paramref name="siteCode"/>; null when neither exists.</returns>
		public DataValues.Value? Find( string name, string? siteCode ) =>
			byName.TryGetValue( name, out var value ) ? value
			: siteCode is not null && byName.TryGetValue( $"{siteCode}.{name}", out value ) ? value
			: null;

		/// <returns>Every value's text by full name, plus <paramref name="siteCode"/>'s values by their names without the site.</returns>
		public IReadOnlyDictionary<string, string?> Texts( string? siteCode ) => textsBySite.GetOrAdd( siteCode ?? "", code =>
		{
			var texts = byName.Values.ToDictionary( v => v.Name, v => v.Text, StringComparer.OrdinalIgnoreCase );
			var prefix = $"{code}.";

			foreach ( var value in byName.Values.Where( v => code.Length > 0 && v.Name.StartsWith( prefix, StringComparison.OrdinalIgnoreCase ) ) )
			{
				texts.TryAdd( value.Name[ prefix.Length.. ], value.Text );
			}

			return texts;
		} );
	}

	/// <remarks>A draft's values are loaded every time and never cached, so live pages never show them.</remarks>
	public Snapshot Get( RtcDbContext db )
	{
		if ( db.DraftSite is not null ) return new Snapshot( DataValues.LoadAsync( db ).GetAwaiter().GetResult() );

		int started;
		var today = ClubTime.Today( TimeProvider.System );

		// Ball Machines reads the season on today, so a new day loads again.
		lock ( gate )
		{
			if ( snapshot is not null && snapshotDay == today ) return snapshot;

			snapshot = null;
			started = version;
		}

		// EF Core's SQLite provider runs async queries synchronously, so waiting here blocks no more than a sync query would.
		var loaded = new Snapshot( DataValues.LoadAsync( db ).GetAwaiter().GetResult() );

		lock ( gate )
		{
			// A save during the load bumps the version, so its stale result isn't kept.
			if ( version == started && snapshot is null )
			{
				snapshot = loaded;
				snapshotDay = today;
			}
		}

		return loaded;
	}

	public void Clear()
	{
		lock ( gate )
		{
			version++;
			snapshot = null;
		}
	}

	public override int SavedChanges( SaveChangesCompletedEventData eventData, int result )
	{
		Clear();
		return result;
	}

	public override ValueTask<int> SavedChangesAsync( SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default )
	{
		Clear();
		return ValueTask.FromResult( result );
	}
}
