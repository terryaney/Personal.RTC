using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Rtc.Web.Data;

public class RtcDbContext( DbContextOptions<RtcDbContext> options ) : DbContext( options )
{
	public static string ConnectionString( string dataPath, string fileName = BrochureDrafts.LiveFileName ) => $"Data Source={Path.Combine( dataPath, fileName )}";

	/// <summary>The site whose brochure draft this context opened; null on live.</summary>
	public string? DraftSite => BrochureDrafts.SiteOf( Database.GetConnectionString() );

	/// <summary>A new context on live, for what a draft request reads only from live (the checklist, the texts that use values); the caller disposes it.</summary>
	public RtcDbContext OpenLive() =>
		new( new DbContextOptionsBuilder<RtcDbContext>().UseSqlite( BrochureDrafts.LiveConnectionString( Database.GetConnectionString()! ) ).Options );

	public DbSet<Site> Sites => Set<Site>();
	public DbSet<SiteSeason> SiteSeasons => Set<SiteSeason>();
	public DbSet<SeasonHours> SeasonHours => Set<SeasonHours>();
	public DbSet<SiteException> SiteExceptions => Set<SiteException>();
	public DbSet<Court> Courts => Set<Court>();
	public DbSet<CourtRate> CourtRates => Set<CourtRate>();
	public DbSet<ClubSettings> ClubSettings => Set<ClubSettings>();
	public DbSet<SiteProgram> SitePrograms => Set<SiteProgram>();
	public DbSet<MembershipDue> MembershipDues => Set<MembershipDue>();
	public DbSet<PriceGroup> PriceGroups => Set<PriceGroup>();
	public DbSet<PriceItem> PriceItems => Set<PriceItem>();
	public DbSet<MediaFolder> MediaFolders => Set<MediaFolder>();
	public DbSet<MediaFile> MediaFiles => Set<MediaFile>();
	public DbSet<Photo> Photos => Set<Photo>();
	public DbSet<Document> Documents => Set<Document>();
	public DbSet<Update> Updates => Set<Update>();
	public DbSet<Event> Events => Set<Event>();
	public DbSet<EventOccurrence> EventOccurrences => Set<EventOccurrence>();
	public DbSet<Pro> Pros => Set<Pro>();
	public DbSet<PageText> PageTexts => Set<PageText>();
	public DbSet<Notification> Notifications => Set<Notification>();
	public DbSet<MaintenanceCheck> MaintenanceChecks => Set<MaintenanceCheck>();
	public DbSet<Member> Members => Set<Member>();
	public DbSet<Membership> Memberships => Set<Membership>();
	public DbSet<PctGroup> PctGroups => Set<PctGroup>();
	public DbSet<PctGroupMember> PctGroupMembers => Set<PctGroupMember>();
	public DbSet<BookingSeries> BookingSeries => Set<BookingSeries>();
	public DbSet<Booking> Bookings => Set<Booking>();
	public DbSet<BookingSegment> BookingSegments => Set<BookingSegment>();
	public DbSet<BookingSlot> BookingSlots => Set<BookingSlot>();
	public DbSet<BookingPlayer> BookingPlayers => Set<BookingPlayer>();
	public DbSet<BookingAudit> BookingAudits => Set<BookingAudit>();
	public DbSet<OutboxEmail> OutboxEmails => Set<OutboxEmail>();
	public DbSet<EmailHold> EmailHolds => Set<EmailHold>();
	public DbSet<TeachingEntry> TeachingEntries => Set<TeachingEntry>();
	public DbSet<DeskShift> DeskShifts => Set<DeskShift>();
	public DbSet<StringingEntry> StringingEntries => Set<StringingEntry>();

	/// <summary>Booking changes may save without a <see cref="BookingAudit"/> row: the importer and test tools.</summary>
	public bool AuditExempt { get; set; }

	/// <summary>The next save needs no audit row: one step of a change whose row comes with a later save, or a save that changed nothing a reader would see.</summary>
	public bool AuditSkipped { get; private set; }

	public void SkipAuditOnce() => AuditSkipped = true;

	/// <summary>Saves one step of a booking change before its audit row is added; call it inside the change's transaction.</summary>
	public async Task SaveAuditStepAsync()
	{
		SkipAuditOnce();
		await SaveChangesAsync();
	}

	public override async Task<int> SaveChangesAsync( bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default )
	{
		try { return await SaveWithAuditIdsAsync( acceptAllChangesOnSuccess, cancellationToken ); }
		finally { AuditSkipped = false; }
	}

	private async Task<int> SaveWithAuditIdsAsync( bool acceptAllChangesOnSuccess, CancellationToken cancellationToken )
	{
		var waiting = ChangeTracker.Entries<BookingAudit>()
			.Where( e => e.State == EntityState.Added && e.Entity.Subject is { } subject && ( e.Entity.BookingId is null || e.Entity.SeriesId is null && subject.Series is not null ) )
			.Select( e => e.Entity )
			.ToList();
		if ( waiting.Count == 0 ) return await base.SaveChangesAsync( acceptAllChangesOnSuccess, cancellationToken );

		// New bookings get their ids only from this save, so the audit rows take them in a second save, in the same transaction.
		await using var own = Database.CurrentTransaction is null ? await Database.BeginTransactionAsync( cancellationToken ) : null;
		var count = await base.SaveChangesAsync( acceptAllChangesOnSuccess, cancellationToken );
		foreach ( var audit in waiting )
		{
			audit.BookingId ??= audit.Subject!.Id;
			audit.SeriesId ??= audit.Subject!.SeriesId;
			audit.Subject = null;
		}
		count += await base.SaveChangesAsync( acceptAllChangesOnSuccess, cancellationToken );
		if ( own is not null ) await own.CommitAsync( cancellationToken );

		return count;
	}

	protected override void ConfigureConventions( ModelConfigurationBuilder configurationBuilder )
	{
		configurationBuilder.Properties<SiteExceptionKind>().HaveConversion<string>();
		configurationBuilder.Properties<ProgramGroup>().HaveConversion<string>();
		configurationBuilder.Properties<ProgramMembership>().HaveConversion<string>();
		configurationBuilder.Properties<MembershipPeriod>().HaveConversion<string>();
		configurationBuilder.Properties<CourtRateKind>().HaveConversion<string>();
		configurationBuilder.Properties<PhotoList>().HaveConversion<string>();
		configurationBuilder.Properties<UpdateImageStyle>().HaveConversion<string>();
		configurationBuilder.Properties<EventTheme>().HaveConversion<string>();
		configurationBuilder.Properties<BookingType>().HaveConversion<string>();
		configurationBuilder.Properties<PaymentMethod>().HaveConversion<string>();
		configurationBuilder.Properties<BookingAuditAction>().HaveConversion<string>();
		configurationBuilder.Properties<RateDays>().HaveConversion<string>();
		configurationBuilder.Properties<RepeatFrequency>().HaveConversion<string>();
		configurationBuilder.Properties<NotificationKind>().HaveConversion<string>();
		configurationBuilder.Properties<OutboxStatus>().HaveConversion<string>();
		configurationBuilder.Properties<EmailFlow>().HaveConversion<string>();
		configurationBuilder.Properties<TeachingKind>().HaveConversion<string>();
	}

	protected override void OnModelCreating( ModelBuilder modelBuilder )
	{
		modelBuilder.Entity<Site>().HasIndex( s => s.Code ).IsUnique();
		modelBuilder.Entity<Document>().HasIndex( d => d.FileName ).IsUnique();
		modelBuilder.Entity<Pro>().HasIndex( p => p.Slug ).IsUnique();
		modelBuilder.Entity<Event>().HasIndex( e => e.Slug ).IsUnique();
		modelBuilder.Entity<PageText>().HasIndex( p => new { p.SiteId, p.Page, p.BlockKey } ).IsUnique();
		modelBuilder.Entity<Notification>().HasIndex( n => n.Kind ).IsUnique();
		modelBuilder.Entity<MaintenanceCheck>().HasIndex( c => new { c.SiteId, c.Page } ).IsUnique();
		modelBuilder.Entity<PriceGroup>( b =>
		{
			b.HasIndex( g => new { g.SiteId, g.Name } ).IsUnique();
			b.HasIndex( g => new { g.SiteId, g.Key } ).IsUnique();
			b.HasIndex( g => new { g.SiteId, g.Code } ).IsUnique();
		} );

		modelBuilder.Entity<PriceItem>( b =>
		{
			b.HasIndex( p => new { p.PriceGroupId, p.Label } ).IsUnique();
			b.HasIndex( p => new { p.PriceGroupId, p.Key } ).IsUnique();
		} );

		modelBuilder.Entity<MembershipDue>( b =>
		{
			b.HasIndex( d => new { d.SiteId, d.Label } ).IsUnique();
			b.HasIndex( d => new { d.SiteId, d.Key } ).IsUnique();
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
			b.HasIndex( p => new { p.SiteId, p.Slug } ).IsUnique().HasFilter( "IsDeleted = 0" );
			b.HasIndex( p => new { p.SiteId, p.Key } ).IsUnique().HasFilter( "IsDeleted = 0" );
			// Scalar JSON columns, so a save's history records them like any other field.
			JsonColumn( b.Property( p => p.Levels ) );
			JsonColumn( b.Property( p => p.Schedules ) );
		} );

		modelBuilder.Entity<MediaFolder>().HasIndex( f => f.Code ).IsUnique();

		modelBuilder.Entity<MediaFile>( b =>
		{
			b.HasIndex( m => m.FilePath ).IsUnique();
			b.HasOne( m => m.EventOccurrence ).WithMany().HasForeignKey( m => m.EventOccurrenceId ).OnDelete( DeleteBehavior.Cascade );
			b.ToTable( t => t.HasCheckConstraint( "CK_MediaFile_FolderOrOccurrence", "( FolderId IS NULL ) <> ( EventOccurrenceId IS NULL )" ) );
		} );

		modelBuilder.Entity<EventOccurrence>( b =>
		{
			b.HasOne( o => o.Image ).WithMany().HasForeignKey( o => o.ImageId ).OnDelete( DeleteBehavior.SetNull );
			b.HasOne( o => o.EntryFormDocument ).WithMany().HasForeignKey( o => o.EntryFormDocumentId ).OnDelete( DeleteBehavior.SetNull );
		} );

		modelBuilder.Entity<Site>( b =>
		{
			b.HasOne( s => s.Photo ).WithMany().HasForeignKey( s => s.PhotoId ).OnDelete( DeleteBehavior.SetNull );
			b.HasOne( s => s.BrochureDocument ).WithMany().HasForeignKey( s => s.BrochureDocumentId ).OnDelete( DeleteBehavior.SetNull );
		} );

		modelBuilder.Entity<Pro>().HasOne( p => p.Photo ).WithMany().HasForeignKey( p => p.PhotoId ).OnDelete( DeleteBehavior.SetNull );

		modelBuilder.Entity<Photo>( b =>
		{
			b.HasOne( p => p.Site ).WithMany().HasForeignKey( p => p.SiteId );
			b.HasOne( p => p.Update ).WithMany( u => u.Photos ).HasForeignKey( p => p.UpdateId ).OnDelete( DeleteBehavior.Cascade );
			b.HasOne( p => p.PriceGroup ).WithMany().HasForeignKey( p => p.PriceGroupId ).OnDelete( DeleteBehavior.Cascade );
			b.ToTable( t => t.HasCheckConstraint(
				"CK_Photo_ListOwner",
				"( List IN ( 'Hero', 'SitePage', 'Shop' ) AND SiteId IS NOT NULL AND PriceGroupId IS NULL AND UpdateId IS NULL )"
				+ " OR ( List = 'Service' AND PriceGroupId IS NOT NULL AND SiteId IS NULL AND UpdateId IS NULL )"
				+ " OR ( List = 'Update' AND UpdateId IS NOT NULL AND SiteId IS NULL AND PriceGroupId IS NULL )"
				+ " OR ( List = 'Home' AND SiteId IS NULL AND PriceGroupId IS NULL AND UpdateId IS NULL )"
			) );
		} );

		modelBuilder.Entity<PctGroup>( b =>
		{
			b.HasIndex( g => new { g.SiteId, g.Name } ).IsUnique().HasFilter( "IsDeleted = 0" );
		} );

		modelBuilder.Entity<PctGroupMember>( b =>
		{
			b.HasIndex( m => new { m.PctGroupId, m.MemberId } ).IsUnique();
			b.HasOne( m => m.PctGroup ).WithMany( g => g.Members ).HasForeignKey( m => m.PctGroupId ).OnDelete( DeleteBehavior.Cascade );
			b.HasOne( m => m.Member ).WithMany().HasForeignKey( m => m.MemberId ).OnDelete( DeleteBehavior.Restrict );
		} );

		modelBuilder.Entity<Member>( b =>
		{
			b.Property( m => m.LastName ).UseCollation( "NOCASE" );
			b.Property( m => m.FirstName ).UseCollation( "NOCASE" );
			b.HasIndex( m => new { m.LastName, m.FirstName } );
			b.HasOne( m => m.MergedIntoMember ).WithMany().HasForeignKey( m => m.MergedIntoMemberId ).OnDelete( DeleteBehavior.Restrict );
		} );
		modelBuilder.Entity<Membership>( b =>
		{
			b.HasIndex( m => new { m.MemberId, m.SiteId } ).IsUnique();
			b.Property( m => m.IsPrimary ).HasDefaultValue( false );
			b.ToTable( t => t.HasCheckConstraint( "CK_Membership_Primary", "IsPrimary = 0 OR PrimaryMemberId IS NULL" ) );
			b.HasOne( m => m.Member ).WithMany( m => m.Memberships ).HasForeignKey( m => m.MemberId ).OnDelete( DeleteBehavior.Restrict );
			b.HasOne( m => m.PrimaryMember ).WithMany().HasForeignKey( m => m.PrimaryMemberId ).OnDelete( DeleteBehavior.Restrict );
			b.HasOne( m => m.MembershipDue ).WithMany().HasForeignKey( m => m.MembershipDueId ).OnDelete( DeleteBehavior.Restrict );
		} );

		modelBuilder.Entity<Booking>( b =>
		{
			b.HasIndex( k => new { k.SiteId, k.Date } );
			b.HasOne( k => k.RainFromBooking ).WithMany().HasForeignKey( k => k.RainFromBookingId ).OnDelete( DeleteBehavior.SetNull );
			b.HasOne( k => k.PctGroup ).WithMany().HasForeignKey( k => k.PctGroupId ).OnDelete( DeleteBehavior.Restrict );
			b.HasOne( k => k.SiteProgram ).WithMany().HasForeignKey( k => k.SiteProgramId ).OnDelete( DeleteBehavior.Restrict );
			b.HasOne( k => k.Event ).WithMany().HasForeignKey( k => k.EventId ).OnDelete( DeleteBehavior.Restrict );
			b.HasOne( k => k.CreatedByMember ).WithMany().HasForeignKey( k => k.CreatedByMemberId ).OnDelete( DeleteBehavior.Restrict );
			b.HasIndex( k => k.CreatedByMemberId );
		} );

		modelBuilder.Entity<BookingAudit>( b =>
		{
			b.HasIndex( a => new { a.SiteId, a.ActionAt } );
			b.HasIndex( a => a.BookingId );
			b.Property( a => a.Details ).HasConversion(
				details => JsonSerializer.Serialize( details, BookingAuditDetails.Json ),
				json => JsonSerializer.Deserialize<BookingAuditDetails>( json, BookingAuditDetails.Json )!,
				new ValueComparer<BookingAuditDetails>(
					( x, y ) => JsonSerializer.Serialize( x, BookingAuditDetails.Json ) == JsonSerializer.Serialize( y, BookingAuditDetails.Json ),
					details => JsonSerializer.Serialize( details, BookingAuditDetails.Json ).GetHashCode(),
					details => details
				)
			);
		} );

		modelBuilder.Entity<OutboxEmail>( b =>
		{
			b.HasIndex( e => new { e.Status, e.NextTry } );
			b.HasIndex( e => e.CreatedAt );
		} );

		modelBuilder.Entity<EmailHold>( b =>
		{
			b.HasIndex( h => new { h.BookingId, h.MemberId } ).IsUnique();
			b.HasIndex( h => h.HoldUntil );
		} );

		modelBuilder.Entity<BookingSeries>( b =>
		{
			b.HasOne( s => s.PctGroup ).WithMany().HasForeignKey( s => s.PctGroupId ).OnDelete( DeleteBehavior.Restrict );
			b.HasOne( s => s.SiteProgram ).WithMany().HasForeignKey( s => s.SiteProgramId ).OnDelete( DeleteBehavior.Restrict );
			b.HasOne( s => s.Event ).WithMany().HasForeignKey( s => s.EventId ).OnDelete( DeleteBehavior.Restrict );
		} );

		modelBuilder.Entity<BookingSlot>( b =>
		{
			b.HasIndex( s => new { s.CourtId, s.Date, s.Slot } ).IsUnique();
			b.HasOne( s => s.Court ).WithMany().HasForeignKey( s => s.CourtId ).OnDelete( DeleteBehavior.Restrict );
		} );

		modelBuilder.Entity<BookingPlayer>( b =>
		{
			b.HasOne( p => p.CourtRate ).WithMany().HasForeignKey( p => p.CourtRateId ).OnDelete( DeleteBehavior.Restrict );
			b.HasOne( p => p.Member ).WithMany().HasForeignKey( p => p.MemberId ).OnDelete( DeleteBehavior.Restrict );
			b.HasOne<Member>().WithMany().HasForeignKey( p => p.PaidByMemberId ).OnDelete( DeleteBehavior.Restrict );
		} );

		modelBuilder.Entity<TeachingEntry>( b =>
		{
			b.Property( t => t.StaffEmail ).UseCollation( "NOCASE" );
			b.HasIndex( t => new { t.StaffEmail, t.BookingId } ).IsUnique();
			b.HasIndex( t => t.Date );
			b.HasOne( t => t.Booking ).WithMany().HasForeignKey( t => t.BookingId ).OnDelete( DeleteBehavior.SetNull );
		} );

		modelBuilder.Entity<DeskShift>( b =>
		{
			b.Property( d => d.StaffEmail ).UseCollation( "NOCASE" );
			b.HasIndex( d => d.StaffEmail, "IX_DeskShift_Open" ).IsUnique().HasFilter( "TimeOut IS NULL" );
			b.HasIndex( d => new { d.StaffEmail, d.Date } );
			b.HasIndex( d => d.Date );
		} );

		modelBuilder.Entity<StringingEntry>( b =>
		{
			b.Property( s => s.StaffEmail ).UseCollation( "NOCASE" );
			b.HasIndex( s => new { s.StaffEmail, s.Date } );
			b.HasIndex( s => s.Date );
			b.HasOne( s => s.Member ).WithMany().HasForeignKey( s => s.MemberId ).OnDelete( DeleteBehavior.SetNull );
		} );

		foreach ( var entityType in modelBuilder.Model.GetEntityTypes() )
		{
			entityType.SetTableName( entityType.ClrType.Name );
		}
	}

	// Compared by their JSON: records holding lists aren't equal by value, so a reference comparer would miss nested edits.
	private static void JsonColumn<T>( Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder<List<T>> property ) => property.HasConversion(
		list => JsonSerializer.Serialize( list, (JsonSerializerOptions?)null ),
		json => JsonSerializer.Deserialize<List<T>>( json, (JsonSerializerOptions?)null ) ?? new List<T>(),
		new ValueComparer<List<T>>(
			( x, y ) => JsonSerializer.Serialize( x, (JsonSerializerOptions?)null ) == JsonSerializer.Serialize( y, (JsonSerializerOptions?)null ),
			list => JsonSerializer.Serialize( list, (JsonSerializerOptions?)null ).GetHashCode(),
			list => JsonSerializer.Deserialize<List<T>>( JsonSerializer.Serialize( list, (JsonSerializerOptions?)null ), (JsonSerializerOptions?)null )!
		)
	);
}
