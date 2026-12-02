using Microsoft.AspNetCore.Http;
using SkiaSharp;

namespace Community.Tests.Infrastructure;

internal static class TestImages
{
	/// <summary>1 × 1 GIF - a valid image in an unsupported format.</summary>
	public static byte[] Gif { get; } = Convert.FromBase64String("R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7");

	/// <summary>Image with the left half red and the right half blue.</summary>
	public static byte[] Create(int width, int height, SKEncodedImageFormat format = SKEncodedImageFormat.Png)
	{
		using var surface = SKSurface.Create(new SKImageInfo(width, height));
		using var red = new SKPaint { Color = SKColors.Red };
		using var blue = new SKPaint { Color = SKColors.Blue };
		surface.Canvas.DrawRect(0, 0, width / 2f, height, red);
		surface.Canvas.DrawRect(width / 2f, 0, width / 2f, height, blue);

		using var image = surface.Snapshot();
		using var data = image.Encode(format, 100);
		return data.ToArray();
	}

	/// <summary>Inserts an EXIF segment with the orientation (and nothing else) right after the JPEG start of image marker.</summary>
	public static byte[] WithExifOrientation(byte[] jpeg, SKEncodedOrigin orientation)
	{
		byte[] app1 =
		[
			0xFF, 0xE1, 0x00, 0x22, // APP1, length 34
			(byte)'E', (byte)'x', (byte)'i', (byte)'f', 0x00, 0x00,
			(byte)'M', (byte)'M', 0x00, 0x2A, 0x00, 0x00, 0x00, 0x08, // TIFF header (big endian), IFD at offset 8
			0x00, 0x01, // 1 entry
			0x01, 0x12, 0x00, 0x03, 0x00, 0x00, 0x00, 0x01, 0x00, (byte)orientation, 0x00, 0x00, // Orientation, SHORT, 1 value
			0x00, 0x00, 0x00, 0x00 // no next IFD
		];

		return [.. jpeg[..2], .. app1, .. jpeg[2..]];
	}

	public static FormFile AsFormFile(byte[] content, string fileName = "avatar.png")
		=> new(new MemoryStream(content), 0, content.Length, "file", fileName);

	public static SKBitmap Decode(BinaryData image, out SKEncodedImageFormat format)
	{
		using var codec = SKCodec.Create(new MemoryStream(image.ToArray()));
		format = codec.EncodedFormat;
		return SKBitmap.Decode(codec);
	}

	public static void AssertColor(SKColor expected, SKColor actual)
	{
		const int tolerance = 40; // lossy WebP

		Assert.True(
			Math.Abs(expected.Red - actual.Red) <= tolerance
			&& Math.Abs(expected.Green - actual.Green) <= tolerance
			&& Math.Abs(expected.Blue - actual.Blue) <= tolerance,
			$"Expected {expected}, got {actual}.");
	}
}
