using Azure.Storage.Blobs;
using Community.Entities.UserProfiles;
using Shared.Extensions;
using Shared.ValueObjects;
using System.Globalization;

namespace Community.Avatars;

/// <summary>
/// Public URLs of avatars - the URL of the container comes from the storage account connection string.
/// URLs contain the version (<c>?v=</c> - the last change in Unix milliseconds, ignored by Blob Storage), so a changed avatar
/// (the same blob, overwritten) has a new URL and is not served from caches.
/// </summary>
internal sealed class AvatarUrls(BlobServiceClient blobServiceClient)
{
	/// <summary>URL of the avatars container (ending with <c>/</c>).</summary>
	public Uri Container { get; } = new($"{blobServiceClient.GetBlobContainerClient(AvatarStorage.ContainerName).Uri.ForBrowser().AbsoluteUri.TrimEnd('/')}/");

	public Uri? Get(UserProfile profile) => Get(Container, profile.UserId, profile.HasAvatar, profile.AvatarChangedAt);

	/// <summary>
	/// For query projections (static, with <see cref="Container" /> passed explicitly) - EF Core evaluates it on the client
	/// for the projected columns and passes the container URL as a query parameter.
	/// </summary>
	public static Uri? Get(Uri container, UserId userId, bool hasAvatar, DateTimeOffset? changedAt)
		=> hasAvatar && changedAt is { } avatarChangedAt
			? new Uri(container, string.Create(CultureInfo.InvariantCulture, $"{AvatarStorage.GetBlobName(userId)}?v={avatarChangedAt.ToUnixTimeMilliseconds()}"))
			: null;
}