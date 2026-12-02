using Community.Core.Avatars;
using Community.Tests.Infrastructure;
using SkiaSharp;
using System.Text;

namespace Community.Tests.Unit;

public sealed class AvatarImageTests
{
	[Theory]
	[InlineData(SKEncodedImageFormat.Png)]
	[InlineData(SKEncodedImageFormat.Jpeg)]
	[InlineData(SKEncodedImageFormat.Webp)]
	public void ConvertsCenterSquareToWebp(SKEncodedImageFormat format)
	{
		// center square of 800 × 400 - columns 200..600, the left half red and the right half blue
		var avatar = Convert(TestImages.Create(800, 400, format));

		using var bitmap = TestImages.Decode(avatar, out var avatarFormat);
		Assert.Equal(SKEncodedImageFormat.Webp, avatarFormat);
		Assert.Equal((AvatarImage.Size, AvatarImage.Size), (bitmap.Width, bitmap.Height));
		TestImages.AssertColor(SKColors.Red, bitmap.GetPixel(128, 256));
		TestImages.AssertColor(SKColors.Blue, bitmap.GetPixel(384, 256));
	}

	[Fact]
	public void AppliesExifOrientation()
	{
		// rotated 90° clockwise for display - the left (red) half becomes the top half
		var jpeg = TestImages.WithExifOrientation(TestImages.Create(200, 100, SKEncodedImageFormat.Jpeg), SKEncodedOrigin.RightTop);

		using var bitmap = TestImages.Decode(Convert(jpeg), out _);
		TestImages.AssertColor(SKColors.Red, bitmap.GetPixel(256, 128));
		TestImages.AssertColor(SKColors.Blue, bitmap.GetPixel(256, 384));
	}

	[Fact]
	public void DropsMetadata()
	{
		var jpeg = TestImages.WithExifOrientation(TestImages.Create(100, 100, SKEncodedImageFormat.Jpeg), SKEncodedOrigin.TopLeft);
		Assert.Contains("Exif", Encoding.ASCII.GetString(jpeg), StringComparison.Ordinal);

		Assert.DoesNotContain("Exif", Encoding.ASCII.GetString(Convert(jpeg).ToArray()), StringComparison.Ordinal);
	}

	public static TheoryData<byte[]> UnsupportedFiles => new()
	{
		TestImages.Gif,
		Encoding.UTF8.GetBytes("not an image"),
		Array.Empty<byte>(),
		TestImages.Create(100, 100)[..64] // truncated PNG header and data
	};

	[Theory]
	[MemberData(nameof(UnsupportedFiles))]
	public void RejectsUnsupportedFiles(byte[] file)
	{
		var (avatar, error) = AvatarImage.Convert(new MemoryStream(file));

		Assert.Null(avatar);
		Assert.NotNull(error);
	}

	[Theory]
	[InlineData(AvatarImage.MaxSourceDimension + 1, 1)]
	[InlineData(1, AvatarImage.MaxSourceDimension + 1)]
	public void RejectsTooLargeDimensions(int width, int height)
	{
		var (avatar, error) = AvatarImage.Convert(new MemoryStream(TestImages.Create(width, height)));

		Assert.Null(avatar);
		Assert.Contains($"{AvatarImage.MaxSourceDimension}", error, StringComparison.Ordinal);
	}

	private static BinaryData Convert(byte[] file)
	{
		var (avatar, error) = AvatarImage.Convert(new MemoryStream(file));
		Assert.Null(error);
		return avatar!;
	}
}
