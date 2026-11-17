using SkiaSharp;

namespace Rtc.Web.Infrastructure.Images;

/// <param name="Width">Stored width in pixels.</param>
/// <param name="Height">Stored height in pixels.</param>
public sealed record ResizedImage( int Width, int Height, long Bytes );

/// <summary>Writes JPEG, PNG or WebP images no larger than a size limit, upright and without metadata.</summary>
public static class ImageResizer
{
	public const int FullSize = 2000;
	public const int ThumbSize = 600;

	/// <param name="maxSize">Longest side in pixels; smaller images keep their size.</param>
	/// <exception cref="InvalidDataException">The input isn't a JPEG, PNG or WebP image.</exception>
	public static ResizedImage Save( Stream input, string targetPath, int maxSize )
	{
		using var codec = SKCodec.Create( input ) ?? throw new InvalidDataException( "Not a readable image." );
		var format = codec.EncodedFormat switch
		{
			SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png or SKEncodedImageFormat.Webp => codec.EncodedFormat,
			_ => throw new InvalidDataException( $"{codec.EncodedFormat} images aren't accepted." )
		};

		using var decoded = SKBitmap.Decode( codec ) ?? throw new InvalidDataException( "The image couldn't be decoded." );
		// Encoding writes no EXIF, so the camera's orientation has to be applied to the pixels first.
		using var upright = Orient( decoded, codec.EncodedOrigin );

		var scale = Math.Min( 1d, maxSize / (double)Math.Max( upright.Width, upright.Height ) );
		var info = new SKImageInfo(
			Math.Max( 1, (int)Math.Round( upright.Width * scale ) ),
			Math.Max( 1, (int)Math.Round( upright.Height * scale ) ),
			upright.ColorType,
			upright.AlphaType );

		using var resized = upright.Resize( info, new SKSamplingOptions( SKCubicResampler.Mitchell ) )
			?? throw new InvalidDataException( "The image couldn't be resized." );
		using var image = SKImage.FromBitmap( resized );
		using var data = image.Encode( format, 85 );

		Directory.CreateDirectory( Path.GetDirectoryName( targetPath )! );
		using ( var file = File.Create( targetPath ) )
		{
			data.SaveTo( file );
		}

		return new ResizedImage( info.Width, info.Height, new FileInfo( targetPath ).Length );
	}

	private static SKBitmap Orient( SKBitmap bitmap, SKEncodedOrigin origin )
	{
		var w = bitmap.Width;
		var h = bitmap.Height;
		var matrix = origin switch
		{
			SKEncodedOrigin.TopRight => new SKMatrix( -1, 0, w, 0, 1, 0, 0, 0, 1 ),
			SKEncodedOrigin.BottomRight => new SKMatrix( -1, 0, w, 0, -1, h, 0, 0, 1 ),
			SKEncodedOrigin.BottomLeft => new SKMatrix( 1, 0, 0, 0, -1, h, 0, 0, 1 ),
			SKEncodedOrigin.LeftTop => new SKMatrix( 0, 1, 0, 1, 0, 0, 0, 0, 1 ),
			SKEncodedOrigin.RightTop => new SKMatrix( 0, -1, h, 1, 0, 0, 0, 0, 1 ),
			SKEncodedOrigin.RightBottom => new SKMatrix( 0, -1, h, -1, 0, w, 0, 0, 1 ),
			SKEncodedOrigin.LeftBottom => new SKMatrix( 0, 1, 0, -1, 0, w, 0, 0, 1 ),
			_ => SKMatrix.Identity
		};

		var swap = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
		var result = new SKBitmap( new SKImageInfo( swap ? h : w, swap ? w : h, bitmap.ColorType, bitmap.AlphaType ) );
		using var canvas = new SKCanvas( result );
		canvas.SetMatrix( matrix );
		canvas.DrawBitmap( bitmap, 0, 0, SKSamplingOptions.Default );
		return result;
	}
}
