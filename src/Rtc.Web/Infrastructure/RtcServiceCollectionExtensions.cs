using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Rtc.Web.Data;

namespace Rtc.Web.Infrastructure;

public static class RtcServiceCollectionExtensions
{
	public static IServiceCollection AddRtcData( this IServiceCollection services, IConfiguration configuration )
	{
		services.AddOptions<RtcOptions>()
			.Bind( configuration.GetSection( RtcOptions.SectionName ) )
			.Validate( o => !string.IsNullOrWhiteSpace( o.DataPath ), "Rtc:DataPath is required." )
			.ValidateOnStart();

		services.AddDbContext<RtcDbContext>( ( sp, options ) =>
			options.UseSqlite( RtcDbContext.ConnectionString( sp.GetRequiredService<IOptions<RtcOptions>>().Value.DataPath ) ) );

		return services;
	}
}
