using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Caching.Memory;

namespace Rtc.Web.Pages.Account;

public enum CodeCheck { Correct, Wrong, Expired }

/// <summary>Emailed sign-in codes, kept only as salted hashes in memory: 10 minutes, 5 tries, 5 codes per address per hour.</summary>
public sealed class SignInCodes( IMemoryCache cache )
{
	private const int MaxAttempts = 5;
	private const int MaxCodesPerHour = 5;
	private static readonly TimeSpan codeLife = TimeSpan.FromMinutes( 10 );

	private sealed class Pending( byte[] salt, byte[] hash )
	{
		public byte[] Salt { get; } = salt;
		public byte[] Hash { get; } = hash;
		public int Attempts;
	}

	private sealed class Counter
	{
		public int Count;
	}

	/// <returns>The code to email; null when the address has already had its codes for this hour.</returns>
	public string? Create( string email )
	{
		var address = Normalize( email );
		var sent = cache.GetOrCreate( $"signin-sent:{address}", entry =>
		{
			entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours( 1 );
			return new Counter();
		} )!;
		if ( Interlocked.Increment( ref sent.Count ) > MaxCodesPerHour )
		{
			return null;
		}

		var code = RandomNumberGenerator.GetInt32( 0, 1_000_000 ).ToString( "D6", CultureInfo.InvariantCulture );
		var salt = RandomNumberGenerator.GetBytes( 16 );
		cache.Set( $"signin-code:{address}", new Pending( salt, Hash( salt, code ) ), codeLife );
		return code;
	}

	/// <summary>A correct code can be used once; the fifth wrong one ends the code.</summary>
	public CodeCheck Check( string email, string code )
	{
		var key = $"signin-code:{Normalize( email )}";
		if ( !cache.TryGetValue<Pending>( key, out var pending ) || pending is null )
		{
			return CodeCheck.Expired;
		}

		if ( CryptographicOperations.FixedTimeEquals( pending.Hash, Hash( pending.Salt, code.Trim() ) ) )
		{
			cache.Remove( key );
			return CodeCheck.Correct;
		}

		if ( Interlocked.Increment( ref pending.Attempts ) >= MaxAttempts )
		{
			cache.Remove( key );
			return CodeCheck.Expired;
		}
		return CodeCheck.Wrong;
	}

	private static string Normalize( string email ) => email.Trim().ToLowerInvariant();

	private static byte[] Hash( byte[] salt, string code ) => HMACSHA256.HashData( salt, Encoding.UTF8.GetBytes( code ) );
}
