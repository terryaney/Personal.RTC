using System.Text.Json;

namespace Rtc.Import.Source;

public sealed record RtcSettings
{
	public int CurrentYear { get; init; }
	public required Facility Indoor { get; init; }
	public required Facility Outdoor { get; init; }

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
	public KeyValue[] MembershipDues { get; init; } = [];
}

public sealed record KeyValue( string Key, string Value );
