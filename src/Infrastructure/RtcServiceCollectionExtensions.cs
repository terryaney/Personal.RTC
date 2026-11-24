using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Rtc.Web.Pages.Account;
using Rtc.Web.Pages.Admin.Maintenance;

namespace Rtc.Web.Infrastructure;

public static class RtcServiceCollectionExtensions
{
	public static IServiceCollection AddRtcData( this IServiceCollection services, IConfiguration configuration )
	{
		services.AddOptions<RtcOptions>()
			.Bind( configuration.GetSection( RtcOptions.SectionName ) )
			.Validate( o => !string.IsNullOrWhiteSpace( o.DataPath ), "Rtc:DataPath is required." )
			.ValidateOnStart();

		services.AddSingleton<SiteValuesCache>();
		services.TryAddSingleton( TimeProvider.System );
		services.AddSingleton<BrochureDrafts>();
		services.AddHttpContextAccessor();
		services.AddDbContext<RtcDbContext>( ( sp, options ) =>
		{
			var drafts = sp.GetRequiredService<BrochureDrafts>();
			var http = sp.GetRequiredService<IHttpContextAccessor>().HttpContext;

			options
				.UseSqlite( drafts.ConnectionString( http is null ? null : DraftPages.SiteFor( http, drafts ) ) )
				.AddInterceptors( sp.GetRequiredService<SiteValuesCache>() );
		} );
		services.AddScoped<SiteValues>();
		services.AddScoped<MediaLibrary>();
		services.AddScoped<MediaUploads>();

		return services;
	}

	/// <summary>Serves <c>{DataPath}/media</c> at <c>/media</c>; browsers keep a copy but check it each time, getting a 304 when it hasn't changed.</summary>
	public static IApplicationBuilder UseRtcMedia( this IApplicationBuilder app )
	{
		var media = Path.Combine( app.ApplicationServices.GetRequiredService<IOptions<RtcOptions>>().Value.DataPath, "media" );
		Directory.CreateDirectory( media );

		return app.UseStaticFiles( new StaticFileOptions
		{
			FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider( media ),
			RequestPath = "/media",
			OnPrepareResponse = context => context.Context.Response.Headers.CacheControl = "public, no-cache"
		} );
	}

	public static IServiceCollection AddRtcSignIn( this IServiceCollection services, IConfiguration configuration )
	{
		// Keys outside the deploy folder, or every app pool recycle signs staff out.
		var dataProtection = services.AddDataProtection()
			.SetApplicationName( "Rtc" )
			.PersistKeysToFileSystem( new DirectoryInfo( Path.Combine( configuration[ $"{RtcOptions.SectionName}:DataPath" ] ?? "", "keys" ) ) );

		if ( OperatingSystem.IsWindows() )
		{
			dataProtection.ProtectKeysWithDpapi( protectToLocalMachine: true );
		}

		services.AddAuthentication( CookieAuthenticationDefaults.AuthenticationScheme )
			.AddCookie( options =>
			{
				options.LoginPath = "/login";
				options.LogoutPath = "/logout";
				options.Cookie.Name = "rtc.staff";
				options.Cookie.SameSite = SameSiteMode.Lax;
				options.ExpireTimeSpan = TimeSpan.FromDays( 30 );
				options.SlidingExpiration = true;
				options.Events.OnValidatePrincipal = StaffPrincipal.ValidateAsync;
				options.Events.OnRedirectToAccessDenied = context =>
				{
					context.Response.StatusCode = StatusCodes.Status403Forbidden;
					return Task.CompletedTask;
				};
			} );

		services.AddAuthorizationBuilder()
			.AddPolicy( nameof( StaffRole.Admin ), policy => policy.RequireRole( nameof( StaffRole.Admin ) ) );

		services.AddRateLimiter( options =>
		{
			options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
			
			options.AddPolicy( LoginModel.RateLimitPolicy, http =>
				HttpMethods.IsPost( http.Request.Method )
					? RateLimitPartition.GetFixedWindowLimiter(
						http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
						_ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromHours( 1 ) }
					)
					: RateLimitPartition.GetNoLimiter( "" )
			);
		} );

		services.AddMemoryCache();
		services.AddSingleton<SignInCodes>();

		return services;
	}
}
