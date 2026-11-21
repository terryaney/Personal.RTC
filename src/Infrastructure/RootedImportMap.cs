using Microsoft.AspNetCore.Components;

namespace Rtc.Web.Infrastructure;

public static class RootedImportMap
{
	// MapStaticAssets writes "./js/…" URLs, which a browser reads against the page's URL, so on a nested page no module matched its fingerprinted entry.
	public static ImportMapDefinition? For( HttpContext context )
	{
		var map = context.GetEndpoint()?.Metadata.GetMetadata<ImportMapDefinition>();
		if ( map is null ) return null;

		var root = $"{context.Request.PathBase}/";
		string Rooted( string url ) => url.StartsWith( "./", StringComparison.Ordinal ) ? root + url[ 2.. ] : url;

		return new ImportMapDefinition(
			map.Imports?.ToDictionary( p => Rooted( p.Key ), p => Rooted( p.Value ) ),
			map.Scopes?.ToDictionary( s => Rooted( s.Key ), s => (IReadOnlyDictionary<string, string>)s.Value.ToDictionary( p => Rooted( p.Key ), p => Rooted( p.Value ) ) ),
			map.Integrity?.ToDictionary( p => Rooted( p.Key ), p => p.Value )
		);
	}
}
