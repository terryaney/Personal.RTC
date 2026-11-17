using System.Text.Json;
using System.Text.Json.Serialization;

namespace Rtc.Import.Source;

public sealed record RtcSettings
{
	public int CurrentYear { get; init; }
	public required Facility Indoor { get; init; }
	public required Facility Outdoor { get; init; }
	public ServiceBlock Privates { get; init; } = new();
	public ServiceBlock Parties { get; init; } = new();
	public ServiceBlock Birthdays { get; init; } = new();
	public SourceEvent[] Events { get; init; } = [];
	public SourceUpdate[] Updates { get; init; } = [];
	public SourceProgram[] Programs { get; init; } = [];

	public static async Task<RtcSettings> LoadAsync( string path, CancellationToken cancellationToken )
	{
		await using var stream = File.OpenRead( path );
		var file = await JsonSerializer.DeserializeAsync<RtcSettingsFile>( stream, cancellationToken: cancellationToken );
		return file?.RTCSettings ?? throw new InvalidDataException( $"{path} has no RTCSettings section." );
	}

	private sealed record RtcSettingsFile( RtcSettings RTCSettings );
}

public sealed record Facility
{
	public string? StartDate { get; init; }
	public string? RegistrationStart { get; init; }
	public string? RegistrationEnd { get; init; }
	public HoursBlock[] HoursOfOperation { get; init; } = [];
	public string[] StringingPolicies { get; init; } = [];
	public KeyValue[] MembershipDues { get; init; } = [];
	public KeyValue[] StringingCosts { get; init; } = [];
	public string? MembershipProcessingFee { get; init; }
	public string? MembershipCancelFee { get; init; }
	public string? MembershipPrepayDiscount { get; init; }
	public string? MemberCourtCost { get; init; }
	public string? PublicGuestFee { get; init; }
	public string? PCTDates { get; init; }
	public string? PCTCost { get; init; }
	public string? FamilyDayCost { get; init; }
	public string? WeekdayPlayPackageCost { get; init; }

	[JsonPropertyName( "RushStringing(48hours)" )]
	public string? RushStringing { get; init; }

	[JsonPropertyName( "ExpressStringing(24hours)" )]
	public string? ExpressStringing { get; init; }

	[JsonPropertyName( "SameDayStringing(inbefore2pm,doneby9pm)" )]
	public string? SameDayStringing { get; init; }

	public string? LaborOnlyStringingCost { get; init; }
	public string? LaborOnlyStringingCostForNaturalGut { get; init; }
}

public sealed record KeyValue( string Key, string Value );

public sealed record HoursBlock( string Key, string[] Values );

public sealed record SourceEvent
{
	public string Title { get; init; } = "";
	public string? Who { get; init; }
	public string? When { get; init; }
	public string? Where { get; init; }
	public string? EntryForm { get; init; }
	public ContentBlock[] Content { get; init; } = [];
}

public sealed record SourceUpdate
{
	public string Title { get; init; } = "";
	public DateTime? Start { get; init; }
	public DateTime? End { get; init; }
	public ContentBlock[] Content { get; init; } = [];
}

public sealed record ContentBlock( string Key, string[] Values );

public sealed record SourceProgram
{
	public string ID { get; init; } = "";
	public string Name { get; init; } = "";
	public string[] Description { get; init; } = [];
	public ProgramBlock? Indoor { get; init; }
	public ProgramBlock? Outdoor { get; init; }
}

public sealed record ProgramBlock
{
	public string? RegistrationDate { get; init; }
	public string? Cost { get; init; }
	public SessionBlock[] Sessions { get; init; } = [];
	public ScheduleBlock[] Schedules { get; init; } = [];
	public string[] Notes { get; init; } = [];
}

public sealed record SessionBlock( string Key, string[] Values );

public sealed record ScheduleBlock( string ID, string[][] Rows );

public sealed record ServiceBlock
{
	public string[] Summary { get; init; } = [];
	public string[] Cost { get; init; } = [];
}
