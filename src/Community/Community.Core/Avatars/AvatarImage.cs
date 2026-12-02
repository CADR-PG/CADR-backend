using SkiaSharp;

namespace Community.Core.Avatars;

/// <summary>Validates an uploaded avatar and normalizes it to a square WebP image of <see cref="Size" /> × <see cref="Size" /> pixels.</summary>
/// <remarks>
/// The avatar is encoded again from the decoded pixels, so nothing from the uploaded file is stored as is - metadata
/// (EXIF with the GPS location, ICC profiles) and data appended to the image (polyglot files) are dropped.
/// </remarks>
internal static class AvatarImage
{
	public const long MaxFileSize = 5 * 1024 * 1024;

	/// <summary>Limits the memory used for decoding (4096 × 4096 RGBA ≈ 64 MB) - protects against decompression bombs.</summary>
	public const int MaxSourceDimension = 4096;

	public const int Size = 512;
	public const string ContentType = "image/webp";

	private const int Quality = 85;

	private static readonly SKEncodedImageFormat[] SupportedFormats = [SKEncodedImageFormat.Jpeg, SKEncodedImageFormat.Png, SKEncodedImageFormat.Webp];

	/// <returns>The WebP avatar, or the error when the file is not a supported image.</returns>
	public static (BinaryData? Avatar, string? Error) Convert(Stream file)
	{
		using var codec = SKCodec.Create(file, out var result);

		if (result != SKCodecResult.Success || !SupportedFormats.Contains(codec.EncodedFormat))
			return (null, "Avatar must be a JPEG, PNG or WebP image.");

		var (width, height) = (codec.Info.Width, codec.Info.Height);
		if (width > MaxSourceDimension || height > MaxSourceDimension)
			return (null, $"Avatar must be at most {MaxSourceDimension} × {MaxSourceDimension} pixels.");

		// converted to sRGB - the avatar is stored without a color profile
		using var srgb = SKColorSpace.CreateSrgb();
		var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul, srgb);
		using var bitmap = new SKBitmap(info);

		// also rejects truncated files - decoders fill the missing part instead of failing
		if (codec.GetPixels(info, bitmap.GetPixels()) != SKCodecResult.Success)
			return (null, "Avatar image is corrupted.");

		using var image = SKImage.FromBitmap(bitmap);
		using var surface = SKSurface.Create(new SKImageInfo(Size, Size, SKColorType.Rgba8888, SKAlphaType.Premul));
		DrawCenterSquare(surface.Canvas, image, codec.EncodedOrigin);

		using var avatar = surface.Snapshot();
		using var webp = avatar.Encode(SKEncodedImageFormat.Webp, Quality);
		return (BinaryData.FromBytes(webp.ToArray()), null);
	}

	/// <summary>Draws the center square of the image as it is displayed (with the EXIF orientation applied), scaled to the avatar size.</summary>
	private static void DrawCenterSquare(SKCanvas canvas, SKImage image, SKEncodedOrigin origin)
	{
		float width = image.Width, height = image.Height;
		var (displayedWidth, displayedHeight) = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom
			? (height, width)
			: (width, height);
		var side = Math.Min(displayedWidth, displayedHeight);
		var orientation = GetOrientation(origin, width, height);

		canvas.Clear(SKColors.Transparent);
		canvas.Scale(Size / side);
		canvas.Translate(-(displayedWidth - side) / 2, -(displayedHeight - side) / 2);
		canvas.Concat(in orientation);
		// mipmaps - downscaling large images without aliasing
		canvas.DrawImage(image, 0, 0, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
	}

	/// <summary>Maps the stored pixels to the displayed image (EXIF orientation).</summary>
	private static SKMatrix GetOrientation(SKEncodedOrigin origin, float width, float height) => origin switch
	{
		SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, width, 0, 1, 0, 0, 0, 1),
		SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, width, 0, -1, height, 0, 0, 1),
		SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, height, 0, 0, 1),
		SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
		SKEncodedOrigin.RightTop => new SKMatrix(0, -1, height, 1, 0, 0, 0, 0, 1),
		SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, height, -1, 0, width, 0, 0, 1),
		SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, width, 0, 0, 1),
		_ => SKMatrix.Identity
	};
}
