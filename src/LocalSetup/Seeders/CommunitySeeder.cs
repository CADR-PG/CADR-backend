using Azure.Storage.Blobs;
using Community.Avatars;
using Community.Database;
using Community.Entities.Chats;
using Community.Entities.Friendships;
using Microsoft.EntityFrameworkCore;
using Shared.Services;
using Shared.ValueObjects;

namespace LocalSetup.Seeders;

internal sealed record CommunityLocalData(
	UserId User, UserId Friend, UserId Inviter, string Greeting, string Reply, IReadOnlyList<AssetLocalData> Avatars);

internal static class CommunitySeeder
{
	public static async Task SeedAsync(CommunityDbContext db, BlobServiceClient storage, ISnowflakeIdProvider ids,
		TimeProvider clock, CommunityLocalData data, CancellationToken cancellationToken)
	{
		await SeedAvatarsAsync(db, storage, clock, data.Avatars, cancellationToken);
		await SeedChatAndFriendshipsAsync(db, ids, clock, data, cancellationToken);
		await db.SaveChangesAsync(cancellationToken);
	}

	private static async Task SeedAvatarsAsync(CommunityDbContext db, BlobServiceClient storage, TimeProvider clock,
		IReadOnlyList<AssetLocalData> avatars, CancellationToken cancellationToken)
	{
		foreach (var avatar in avatars)
		{
			UserId userId = avatar.Id;
			var profile = await db.UserProfiles.SingleAsync(p => p.UserId == userId, cancellationToken);

			// A removed avatar is different from a missing blob after a storage reset.
			if (profile is { HasAvatar: false, AvatarChangedAt: not null })
			{
				continue;
			}

			await BlobStorageSeeder.EnsureAsync(storage, AvatarStorage.ContainerName,
				AvatarStorage.GetBlobName(userId), avatar, cancellationToken);
			if (!profile.HasAvatar)
			{
				profile.ChangeAvatar(clock.GetUtcNow().AddDays(-1));
			}
		}
	}

	private static async Task SeedChatAndFriendshipsAsync(CommunityDbContext db, ISnowflakeIdProvider ids,
		TimeProvider clock, CommunityLocalData data, CancellationToken cancellationToken)
	{
		var (lower, higher) = UserId.GetLowerAndHigherUserId(data.User, data.Friend);
		var chatExists = await db.Chats.AnyAsync(
			chat => chat.DirectChatLowerUserId == lower && chat.DirectChatHigherUserId == higher, cancellationToken);
		if (chatExists)
		{
			// Do not replay the conversation or undo changes to the sample friendships.
			return;
		}

		var chat = Chat.CreateDirectChat(data.User, data.Friend, ids, clock);
		chat.Messages.Add(ChatMessage.UserMessage(chat.Id, data.User, Guid.NewGuid(), data.Greeting, null, ids, clock));
		chat.Messages.Add(ChatMessage.UserMessage(chat.Id, data.Friend, Guid.NewGuid(), data.Reply, null, ids, clock));
		db.Chats.Add(chat);

		var friends = await db.Friendships.AnyAsync(
			f => f.LowerUserId == lower && f.HigherUserId == higher, cancellationToken);
		if (!friends)
		{
			db.Friendships.Add(new Friendship { LowerUserId = lower, HigherUserId = higher, StartedAt = clock.GetUtcNow() });
		}

		var requestExists = await db.FriendRequests.AnyAsync(
			r => r.SenderId == data.Inviter && r.ReceiverId == data.User, cancellationToken);
		if (!requestExists)
		{
			db.FriendRequests.Add(FriendRequest.CreateSent(data.Inviter, data.User, clock));
		}
	}
}
