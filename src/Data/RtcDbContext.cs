using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Rtc.Web.Data;

public class RtcDbContext( DbContextOptions<RtcDbContext> options ) : DbContext( options )
{
	public static string ConnectionString( string dataPath ) => $"Data Source={Path.Combine( dataPath, "rtc.db" )}";

	public DbSet<Site> Sites => Set<Site>();
	public DbSet<SiteSeason> SiteSeasons => Set<SiteSeason>();
	public DbSet<SeasonHours> SeasonHours => Set<SeasonHours>();
	public DbSet<SiteException> SiteExceptions => Set<SiteException>();
	public DbSet<Court> Courts => Set<Court>();
	public DbSet<CourtRate> CourtRates => Set<CourtRate>();
	public DbSet<ProgramFamily> ProgramFamilies => Set<ProgramFamily>();
	public DbSet<SiteProgram> SitePrograms => Set<SiteProgram>();
	public DbSet<MembershipDue> MembershipDues => Set<MembershipDue>();
	public DbSet<PriceGroup> PriceGroups => Set<PriceGroup>();
	public DbSet<PriceItem> PriceItems => Set<PriceItem>();
	public DbSet<Service> Services => Set<Service>();
	public DbSet<Photo> Photos => Set<Photo>();
	public DbSet<Document> Documents => Set<Document>();
	public DbSet<Update> Updates => Set<Update>();
	public DbSet<EventSeries> EventSeries => Set<EventSeries>();
	public DbSet<Event> Events => Set<Event>();
	public DbSet<Pro> Pros => Set<Pro>();
	public DbSet<PageText> PageTexts => Set<PageText>();
	public DbSet<ContentHistory> ContentHistory => Set<ContentHistory>();
	public DbSet<MaintenanceCheck> MaintenanceChecks => Set<MaintenanceCheck>();

	protected override void ConfigureConventions( ModelConfigurationBuilder configurationBuilder )
	{
		configurationBuilder.Properties<SiteExceptionKind>().HaveConversion<string>();
		configurationBuilder.Properties<ProgramGroup>().HaveConversion<string>();
		configurationBuilder.Properties<ProgramMembership>().HaveConversion<string>();
		configurationBuilder.Properties<MembershipPeriod>().HaveConversion<string>();
		configurationBuilder.Properties<CourtRateKind>().HaveConversion<string>();
		configurationBuilder.Properties<HistoryAction>().HaveConversion<string>();
	}

	protected override void OnModelCreating( ModelBuilder modelBuilder )
	{
		modelBuilder.Entity<Site>().HasIndex( s => s.Code ).IsUnique();
		modelBuilder.Entity<Document>().HasIndex( d => d.FileName ).IsUnique();
		modelBuilder.Entity<Pro>().HasIndex( p => p.Slug ).IsUnique();
		modelBuilder.Entity<PageText>().HasIndex( p => new { p.SiteId, p.Page, p.BlockKey } ).IsUnique();
		modelBuilder.Entity<MaintenanceCheck>().HasIndex( c => new { c.SiteId, c.Page } ).IsUnique();
		modelBuilder.Entity<EventSeries>().HasIndex( s => s.Name ).IsUnique();
		modelBuilder.Entity<ProgramFamily>().HasIndex( f => f.Code ).IsUnique();
		modelBuilder.Entity<PriceGroup>( b =>
		{
			b.HasIndex( g => new { g.SiteId, g.Name } ).IsUnique().HasFilter( "IsDeleted = 0" );
			b.HasIndex( g => new { g.SiteId, g.Key } ).IsUnique().HasFilter( "IsDeleted = 0" );
		} );

		modelBuilder.Entity<PriceItem>( b =>
		{
			b.HasIndex( p => new { p.PriceGroupId, p.Label } ).IsUnique().HasFilter( "IsDeleted = 0" );
			b.HasIndex( p => new { p.PriceGroupId, p.Key } ).IsUnique().HasFilter( "IsDeleted = 0" );
		} );

		modelBuilder.Entity<MembershipDue>( b =>
		{
			b.HasIndex( d => new { d.SiteId, d.Label } ).IsUnique().HasFilter( "IsDeleted = 0" );
			b.HasIndex( d => new { d.SiteId, d.Key } ).IsUnique().HasFilter( "IsDeleted = 0" );
		} );

		modelBuilder.Entity<CourtRate>( b =>
		{
			b.HasIndex( r => new { r.SiteId, r.Name } ).IsUnique().HasFilter( "IsDeleted = 0" );
			b.HasIndex( r => new { r.SiteId, r.Key } ).IsUnique().HasFilter( "IsDeleted = 0" );
			b.Property( r => r.Windows ).HasConversion(
				windows => JsonSerializer.Serialize( windows, (JsonSerializerOptions?)null ),
				json => JsonSerializer.Deserialize<List<RateWindow>>( json, (JsonSerializerOptions?)null ) ?? new List<RateWindow>(),
				new ValueComparer<List<RateWindow>>( ( x, y ) => x!.SequenceEqual( y! ), w => w.Aggregate( 0, ( hash, x ) => HashCode.Combine( hash, x ) ), w => w.ToList() )
			);
		} );

		modelBuilder.Entity<SiteProgram>( b =>
		{
			b.HasIndex( p => new { p.SiteId, p.ProgramFamilyId, p.Variant } ).IsUnique();
			b.ComplexCollection( p => p.Levels, j => j.ToJson() );
			b.ComplexCollection( p => p.Sessions, j => j.ToJson() );
			b.ComplexCollection( p => p.Timetables, j => j.ToJson() );
		} );

		modelBuilder.Entity<Photo>( b =>
		{
			b.HasOne( p => p.HeroSite ).WithMany().HasForeignKey( p => p.HeroSiteId );
			b.HasOne( p => p.Site ).WithMany().HasForeignKey( p => p.SiteId );
		} );

		foreach ( var entityType in modelBuilder.Model.GetEntityTypes() )
		{
			entityType.SetTableName( entityType.ClrType.Name );
		}
	}
}
