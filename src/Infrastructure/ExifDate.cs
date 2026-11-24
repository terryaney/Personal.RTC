using System.Buffers.Binary;
using System.Globalization;
using System.Text;

namespace Rtc.Web.Infrastructure;

/// <summary>Reads the date a photo was taken from its EXIF block (JPEG APP1, PNG eXIf or WebP EXIF chunk).</summary>
public static class ExifDate
{
	private const ushort ExifIfdPointer = 0x8769;
	private const ushort DateTimeOriginal = 0x9003;
	private const ushort DateTimeDigitized = 0x9004;
	private const ushort DateTime = 0x0132;

	/// <returns>The original capture date, else the digitized or file date the camera wrote; null when the image has none or it can't be read.</returns>
	public static DateOnly? Read( ReadOnlySpan<byte> image )
	{
		try
		{
			return Tiff( image ) is { Length: > 0 } tiff ? FromTiff( tiff ) : null;
		}
		catch ( ArgumentOutOfRangeException )
		{
			return null;
		}
	}

	/// <returns>The EXIF block's TIFF bytes, or empty.</returns>
	private static ReadOnlySpan<byte> Tiff( ReadOnlySpan<byte> image )
	{
		if ( image.Length > 4 && image[ 0 ] == 0xFF && image[ 1 ] == 0xD8 )
		{
			var at = 2;
			while ( at + 4 <= image.Length && image[ at ] == 0xFF )
			{
				var marker = image[ at + 1 ];
				var length = BinaryPrimitives.ReadUInt16BigEndian( image[ ( at + 2 ).. ] );

				if ( marker == 0xE1 && image.Slice( at + 4, 6 ).SequenceEqual( "Exif\0\0"u8 ) ) return image.Slice( at + 10, length - 8 );
				if ( marker == 0xDA ) break;

				at += 2 + length;
			}

			return [];
		}

		if ( image.Length > 8 && image[ ..8 ].SequenceEqual( new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A } ) )
		{
			for ( var at = 8; at + 8 <= image.Length; )
			{
				var length = (int)BinaryPrimitives.ReadUInt32BigEndian( image[ at.. ] );
				if ( length < 0 ) return [];
				if ( image.Slice( at + 4, 4 ).SequenceEqual( "eXIf"u8 ) ) return image.Slice( at + 8, length );

				at += 12 + length;
			}

			return [];
		}

		if ( image.Length > 12 && image[ ..4 ].SequenceEqual( "RIFF"u8 ) && image.Slice( 8, 4 ).SequenceEqual( "WEBP"u8 ) )
		{
			for ( var at = 12; at + 8 <= image.Length; )
			{
				var length = (int)BinaryPrimitives.ReadUInt32LittleEndian( image[ ( at + 4 ).. ] );
				if ( length < 0 ) return [];
				if ( image.Slice( at, 4 ).SequenceEqual( "EXIF"u8 ) )
				{
					var chunk = image.Slice( at + 8, length );
					return chunk.StartsWith( "Exif\0\0"u8 ) ? chunk[ 6.. ] : chunk;
				}

				at += 8 + length + ( length & 1 );
			}
		}

		return [];
	}

	private static DateOnly? FromTiff( ReadOnlySpan<byte> tiff )
	{
		var little = tiff[ 0 ] == (byte)'I';
		var first = U32( tiff, 4, little );
		var dates = new Dictionary<ushort, DateOnly>();

		ReadIfd( tiff, first, little, dates, out var exifIfd );
		if ( exifIfd is { } exif )
		{
			ReadIfd( tiff, exif, little, dates, out _ );
		}

		foreach ( var tag in new[] { DateTimeOriginal, DateTimeDigitized, DateTime } )
		{
			if ( dates.TryGetValue( tag, out var date ) ) return date;
		}

		return null;
	}

	private static void ReadIfd( ReadOnlySpan<byte> tiff, uint offset, bool little, Dictionary<ushort, DateOnly> dates, out uint? exifIfd )
	{
		exifIfd = null;
		var count = U16( tiff, (int)offset, little );

		for ( var i = 0; i < count; i++ )
		{
			var entry = (int)offset + 2 + i * 12;
			var tag = U16( tiff, entry, little );

			if ( tag == ExifIfdPointer )
			{
				exifIfd = U32( tiff, entry + 8, little );
			}
			else if ( tag is DateTimeOriginal or DateTimeDigitized or DateTime && U32( tiff, entry + 4, little ) >= 19 )
			{
				var text = Encoding.ASCII.GetString( tiff.Slice( (int)U32( tiff, entry + 8, little ), 19 ) );
				if ( System.DateTime.TryParseExact( text, "yyyy:MM:dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var taken ) )
				{
					dates[ tag ] = DateOnly.FromDateTime( taken );
				}
			}
		}
	}

	private static ushort U16( ReadOnlySpan<byte> data, int at, bool little ) =>
		little ? BinaryPrimitives.ReadUInt16LittleEndian( data[ at.. ] ) : BinaryPrimitives.ReadUInt16BigEndian( data[ at.. ] );

	private static uint U32( ReadOnlySpan<byte> data, int at, bool little ) =>
		little ? BinaryPrimitives.ReadUInt32LittleEndian( data[ at.. ] ) : BinaryPrimitives.ReadUInt32BigEndian( data[ at.. ] );
}
