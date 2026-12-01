using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Rtc.Web.Pages.Admin.History;

/// <summary>Records what each admin save changed on a row, and reads it back for Restore.</summary>
public static class ContentHistoryWriter
{
	/// <summary>The success message for a save that changed no field; the checklist prompt doesn't follow it.</summary>
	public const string NothingChanged = "Nothing changed.";

	/// <summary>Adds a history row holding the fields this request changed on <paramref name="row"/>, before and after; the caller saves.</summary>
	/// <param name="itemName">The child row's name (e.g. a rate's), or null for the page's own row.</param>
	/// <returns>False, and nothing added, when no field changed.</returns>
	public static bool AddChanges( RtcDbContext db, object row, string pageTitle, string? itemName, string changedBy, DateTime changedAt, HistoryAction action = HistoryAction.Modified )
	{
		db.ChangeTracker.DetectChanges();

		var entry = db.Entry( row );
		var changed = entry.Properties
			.Where( p => p.IsModified && !Untracked( p.Metadata ) && !p.Metadata.GetValueComparer().Equals( p.OriginalValue, p.CurrentValue ) )
			.ToList();

		if ( changed.Count == 0 ) return false;

		Add( db, entry, pageTitle, itemName, action, changedBy, changedAt,
			changed.ToDictionary( p => p.Metadata.Name, p => p.OriginalValue ),
			changed.ToDictionary( p => p.Metadata.Name, p => p.CurrentValue )
		);

		return true;
	}

	/// <summary>Adds a history row for a row just inserted; call after the insert is saved, so its id exists, then save again.</summary>
	public static void AddCreated( RtcDbContext db, object row, string pageTitle, string? itemName, string changedBy, DateTime changedAt )
	{
		var entry = db.Entry( row );

		Add( db, entry, pageTitle, itemName, HistoryAction.Added, changedBy, changedAt,
			[],
			entry.Properties
				.Where( p => !p.Metadata.IsPrimaryKey() && !p.Metadata.IsForeignKey() && !Untracked( p.Metadata ) && !IsEmpty( p.CurrentValue ) )
				.ToDictionary( p => p.Metadata.Name, p => p.CurrentValue )
		);
	}

	// Restore puts Before values back; a restored counter would hand a deleted level's key to a new one.
	private static bool Untracked( IProperty property ) => property.DeclaringType.ClrType == typeof( SiteProgram ) && property.Name == nameof( SiteProgram.NextKey );

	private static bool IsEmpty( object? value ) => value switch
	{
		null => true,
		string text => text.Length == 0,
		bool flag => !flag,
		System.Collections.ICollection items => items.Count == 0,
		_ => false
	};

	private static void Add(
		RtcDbContext db, EntityEntry entry, string pageTitle, string? itemName, HistoryAction action, string changedBy, DateTime changedAt,
		Dictionary<string, object?> before, Dictionary<string, object?> after )
	{
		var id = (int)entry.Property( "Id" ).CurrentValue!;

		db.ContentHistory.Add( new ContentHistory
		{
			TableName = entry.Metadata.GetTableName()!,
			RowId = id,
			SiteId = entry.Entity is Site ? id : SiteIdOf( entry ),
			PageTitle = pageTitle,
			ItemName = itemName,
			Action = action,
			BeforeJson = JsonSerializer.Serialize( before ),
			AfterJson = JsonSerializer.Serialize( after ),
			ChangedBy = changedBy,
			ChangedAt = changedAt
		} );
	}

	/// <returns>The row's own <c>SiteId</c>, else its loaded required parent's (a <see cref="PriceItem"/>'s group), else a photo's loaded price group's; null for club-wide rows, including an event whose <c>SiteId</c> only says where it is.</returns>
	private static int? SiteIdOf( EntityEntry entry )
	{
		if ( entry.Entity is Photo photo ) return photo.SiteId ?? photo.PriceGroup?.SiteId;

		if ( entry.Entity is Event or EventOccurrence ) return null;

		if ( entry.Metadata.FindProperty( nameof( CourtRate.SiteId ) ) is not null ) return (int?)entry.Property( nameof( CourtRate.SiteId ) ).CurrentValue;

		// Only a required parent owns the row: an Update's optional Event has a site, but the update stays club-wide.
		var parent = entry.References
			.Where( r => r.Metadata is INavigation { IsOnDependent: true, ForeignKey.IsRequired: true } )
			.Select( r => r.TargetEntry )
			.FirstOrDefault( t => t?.Metadata.FindProperty( nameof( CourtRate.SiteId ) ) is not null );

		return parent is null ? null : (int?)parent.Property( nameof( CourtRate.SiteId ) ).CurrentValue;
	}

	/// <returns>The stored values by property name, typed for the entity; columns no longer on the entity are left out.</returns>
	public static Dictionary<string, object?> Read( IEntityType entityType, string json )
	{
		var values = new Dictionary<string, object?>();
		using var document = JsonDocument.Parse( json );

		foreach ( var property in entityType.GetProperties().Where( p => !p.IsPrimaryKey() ) )
		{
			if ( document.RootElement.TryGetProperty( property.Name, out var value ) )
			{
				values[ property.Name ] = value.Deserialize( property.ClrType );
			}
		}

		return values;
	}

	public static IEntityType? FindTable( RtcDbContext db, string tableName ) =>
		db.Model.GetEntityTypes().FirstOrDefault( t => t.GetTableName() == tableName );
}
