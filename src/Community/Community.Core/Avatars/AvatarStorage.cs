using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.Extensions.Logging;
using Shared.ValueObjects;

namespace Community.Core.Avatars;

/// <summary>
/// Every user has one avatar blob, <c>{userId}.webp</c>, overwritten on change. Avatars are public - the container allows
/// anonymous read access to blobs (not listing), and clients load them directly from Blob Storage (or a CDN in front of it)
/// using <see cref="AvatarUrls" />.
/// </summary>
internal sealed class AvatarStorage(BlobServiceClient blobServiceClient, ILogger<AvatarStorage> logger)
{
	public const string ContainerName = "community-avatars";

	/// <summary>URLs are versioned (<see cref="AvatarUrls" />), so every version can be cached for a long time.</summary>
	private const string CacheControl = "public, max-age=31536000";

	private readonly BlobContainerClient _container = blobServiceClient.GetBlobContainerClient(ContainerName);

	public static string GetBlobName(UserId userId) => $"{userId}.webp";

	public Task Upload(UserId userId, BinaryData image, CancellationToken cancellationToken)
		=> _container.GetBlobClient(GetBlobName(userId)).UploadAsync(image, new BlobUploadOptions
		{
			HttpHeaders = new BlobHttpHeaders { ContentType = AvatarImage.ContentType, CacheControl = CacheControl }
		}, cancellationToken);

	/// <summary>
	/// Best effort - a blob that failed to be deleted is not referenced by the profile (and is overwritten by the next upload),
	/// so the failure is logged instead of failing the request.
	/// </summary>
	/// <remarks>Not cancellable - it runs after the change was committed.</remarks>
	public async Task TryDelete(UserId userId)
	{
		try
		{
			await _container.DeleteBlobIfExistsAsync(GetBlobName(userId), cancellationToken: CancellationToken.None);
		}
		catch (RequestFailedException exception)
		{
			logger.LogWarning(exception, "Failed to delete the avatar blob of user {UserId}", userId);
		}
	}

	public Task CreateContainerIfNotExists(CancellationToken cancellationToken)
		=> _container.CreateIfNotExistsAsync(PublicAccessType.Blob, cancellationToken: cancellationToken);
}
