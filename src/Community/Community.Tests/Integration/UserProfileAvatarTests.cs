using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Community.Core.Avatars;
using Community.Core.Entities.UserProfiles;
using Community.Core.Features.ChatMessages;
using Community.Core.Features.ChatParticipants;
using Community.Core.Features.Chats;
using Community.Core.Features.FriendRequests;
using Community.Core.Features.Friends;
using Community.Core.Features.UserBlocks;
using Community.Core.Features.UserProfiles;
using Community.Core.Models.Chats;
using Community.Core.Models.Friendships;
using Community.Core.Models.Profiles;
using Community.Tests.Infrastructure;
using Microsoft.AspNetCore.Http;
using Shared.Services;
using Shared.ValueObjects;
using SkiaSharp;

namespace Community.Tests.Integration;

public sealed class UserProfileAvatarTests(PostgresFixture postgres, AzuriteFixture azurite)
	: IntegrationTest(postgres, azurite), IClassFixture<AzuriteFixture>
{
	private readonly BlobContainerClient _container = azurite.BlobServiceClient.GetBlobContainerClient(AvatarStorage.ContainerName);

	[Fact]
	public async Task ChangedAvatarIsStoredAsPublicImmutableWebp()
	{
		var userId = await Host.CreateUser("Alice");

		var profile = await ChangeAvatar(userId);

		Assert.Equal(new Uri($"{_container.Uri.AbsoluteUri}/{userId}.webp?v={Host.Clock.GetUtcNow().ToUnixTimeMilliseconds()}"), profile.AvatarUrl);
		Assert.Equal(UserProfile.MaxAvatarChangesPerDay - 1, profile.AvatarChangeLimit.RemainingEdits);

		// readable anonymously
		using var http = new HttpClient();
		using var response = await http.GetAsync(profile.AvatarUrl);
		response.EnsureSuccessStatusCode();
		Assert.Equal(AvatarImage.ContentType, response.Content.Headers.ContentType?.MediaType);
		Assert.Equal("public, max-age=31536000", response.Headers.CacheControl?.ToString());

		using var bitmap = TestImages.Decode(BinaryData.FromBytes(await response.Content.ReadAsByteArrayAsync()), out var format);
		Assert.Equal(SKEncodedImageFormat.Webp, format);
		Assert.Equal((AvatarImage.Size, AvatarImage.Size), (bitmap.Width, bitmap.Height));
	}

	[Fact]
	public async Task ChangingAvatarOverwritesTheBlobAndChangesTheUrlVersion()
	{
		var userId = await Host.CreateUser("Alice");
		var blob = _container.GetBlobClient($"{userId}.webp");
		var first = (await ChangeAvatar(userId)).AvatarUrl;
		var firstETag = (await blob.GetPropertiesAsync()).Value.ETag;

		Host.Clock.Advance(TimeSpan.FromMinutes(1));
		var second = (await ChangeAvatar(userId)).AvatarUrl;

		Assert.NotEqual(first, second);
		Assert.Equal(first!.GetLeftPart(UriPartial.Path), second!.GetLeftPart(UriPartial.Path));
		Assert.NotEqual(firstETag, (await blob.GetPropertiesAsync()).Value.ETag);
		Assert.Single(_container.GetBlobs(BlobTraits.None, BlobStates.None, $"{userId}", CancellationToken.None));
		Assert.Equal(second, ResultAssert.Ok<MyUserProfileReadModel>(await Host.Send(s => new GetMyUserProfile(As(userId), s.DbContext, s.TimeProvider, s.AvatarUrls))).AvatarUrl);
	}

	[Fact]
	public async Task AvatarChangesAreLimitedPerUtcDaySeparatelyFromProfileEdits()
	{
		var userId = await Host.CreateUser("Alice");
		for (var change = 1; change <= UserProfile.MaxAvatarChangesPerDay; change++)
			Assert.Equal(UserProfile.MaxAvatarChangesPerDay - change, (await ChangeAvatar(userId)).AvatarChangeLimit.RemainingEdits);

		var limited = await Host.Send(s => new ChangeMyUserProfileAvatar(As(userId), s.DbContext, s.AvatarStorage, s.AvatarUrls, s.TimeProvider, TestImages.AsFormFile(TestImages.Create(10, 10))));
		var error = ResultAssert.Error(limited, "UserProfile.AvatarChangeLimitReached", 429);
		Assert.Contains(error.Details!, detail => detail.Context == "resetsAt");

		// removing is not limited and does not restore the limit
		var removed = ResultAssert.Ok<MyUserProfileReadModel>(await Host.Send(s => new RemoveMyUserProfileAvatar(As(userId), s.DbContext, s.AvatarStorage, s.AvatarUrls, s.TimeProvider)));
		Assert.Equal(0, removed.AvatarChangeLimit.RemainingEdits);
		Assert.Equal(UserProfile.MaxEditsPerDay, removed.EditLimit.RemainingEdits);

		Host.Clock.SetUtcNow(new DateTimeOffset(Host.Clock.GetUtcNow().UtcDateTime.Date.AddDays(1), TimeSpan.Zero));
		Assert.Equal(UserProfile.MaxAvatarChangesPerDay - 1, (await ChangeAvatar(userId)).AvatarChangeLimit.RemainingEdits);
	}

	[Fact]
	public async Task RemovingAvatarDeletesTheBlobAndIsIdempotent()
	{
		var userId = await Host.CreateUser("Alice");
		await ChangeAvatar(userId);

		var removed = ResultAssert.Ok<MyUserProfileReadModel>(await Host.Send(s => new RemoveMyUserProfileAvatar(As(userId), s.DbContext, s.AvatarStorage, s.AvatarUrls, s.TimeProvider)));
		Assert.Null(removed.AvatarUrl);
		Assert.False(await _container.GetBlobClient($"{userId}.webp").ExistsAsync());

		Assert.Null(ResultAssert.Ok<MyUserProfileReadModel>(await Host.Send(s => new RemoveMyUserProfileAvatar(As(userId), s.DbContext, s.AvatarStorage, s.AvatarUrls, s.TimeProvider))).AvatarUrl);
	}

	[Fact]
	public async Task InvalidAvatarIsRejectedWithoutChangingTheProfile()
	{
		var userId = await Host.CreateUser("Alice");

		ResultAssert.Error(await Host.Send(s => new ChangeMyUserProfileAvatar(As(userId), s.DbContext, s.AvatarStorage, s.AvatarUrls, s.TimeProvider, null)), "UserProfile.InvalidAvatar", 400);
		ResultAssert.Error(await Host.Send(s => new ChangeMyUserProfileAvatar(As(userId), s.DbContext, s.AvatarStorage, s.AvatarUrls, s.TimeProvider, TestImages.AsFormFile(TestImages.Gif, "avatar.gif"))),
			"UserProfile.InvalidAvatar", 400);
		ResultAssert.Error(await Host.Send(s => new ChangeMyUserProfileAvatar(As(userId), s.DbContext, s.AvatarStorage, s.AvatarUrls, s.TimeProvider, TestImages.AsFormFile(TestImages.Create(AvatarImage.MaxSourceDimension + 1, 1)))),
			"UserProfile.InvalidAvatar", 400);
		ResultAssert.Error(await Host.Send(s => new ChangeMyUserProfileAvatar(As(userId), s.DbContext, s.AvatarStorage, s.AvatarUrls, s.TimeProvider, new FormFile(Stream.Null, 0, AvatarImage.MaxFileSize + 1, "file", "avatar.png"))),
			"UserProfile.AvatarTooLarge", 413);

		var profile = ResultAssert.Ok<MyUserProfileReadModel>(await Host.Send(s => new GetMyUserProfile(As(userId), s.DbContext, s.TimeProvider, s.AvatarUrls)));
		Assert.Null(profile.AvatarUrl);
		Assert.Equal(UserProfile.MaxAvatarChangesPerDay, profile.AvatarChangeLimit.RemainingEdits);
	}

	[Fact]
	public async Task AvatarIsIncludedInProfileSummaries()
	{
		var marker = Guid.NewGuid().ToString("N")[..10];
		var alice = await Host.CreateUser("Alice", marker);
		var bob = await Host.CreateUser("Bob", marker);
		var carol = await Host.CreateUser("Carol", marker);
		var dave = await Host.CreateUser("Dave", marker);
		var avatar = (await ChangeAvatar(alice)).AvatarUrl;

		await MakeFriends(alice, bob);
		await SendFriendRequest(alice, carol);
		await Block(dave, alice);
		var chat = await StartDirectChat(bob, alice);
		var message = await SendMessage(alice, chat);
		ResultAssert.NoContent(await Host.Send(s => new PinChatMessage(As(bob), chat, message.Id, s.DbContext, s.TimeProvider, s.IdProvider, s.RealtimeNotifier)));

		Assert.Equal(avatar, message.Sender.AvatarUrl);
		Assert.Equal(avatar, Profile(ResultAssert.Ok<OffsetPaginated<UserProfileSummaryReadModel>>(
			await Host.Send(s => new GetPaginatedUserProfiles(As(bob), marker, s.DbContext, s.AvatarUrls))).Items, alice).AvatarUrl);
		Assert.Null(Profile(ResultAssert.Ok<OffsetPaginated<UserProfileSummaryReadModel>>(
			await Host.Send(s => new GetPaginatedUserProfiles(As(alice), marker, s.DbContext, s.AvatarUrls))).Items, bob).AvatarUrl);
		Assert.Equal(avatar, Assert.Single(ResultAssert.Ok<OffsetPaginated<FriendReadModel>>(
			await Host.Send(s => new GetFriends(As(bob), null, null, s.DbContext, s.AvatarUrls))).Items).Profile.AvatarUrl);
		Assert.Equal(avatar, Assert.Single(ResultAssert.Ok<OffsetPaginated<IncomingFriendRequestReadModel>>(
			await Host.Send(s => new GetIncomingFriendRequests(As(carol), null, null, s.DbContext, s.AvatarUrls))).Items).Profile.AvatarUrl);
		Assert.Equal(avatar, Assert.Single(ResultAssert.Ok<OffsetPaginated<BlockedUserReadModel>>(
			await Host.Send(s => new GetBlockedUsers(As(dave), null, null, s.DbContext, s.AvatarUrls))).Items).Profile.AvatarUrl);
		Assert.Equal(avatar, Assert.Single(ResultAssert.Ok<OffsetPaginated<ChatReadModel>>(
			await Host.Send(s => new GetPaginatedChats(As(bob), null, s.DbContext, s.AvatarUrls))).Items).Counterpart!.AvatarUrl);
		Assert.Equal(avatar, Assert.Single(ResultAssert.Ok<Listed<ChatParticipantReadModel>>(
			await Host.Send(s => new GetChatParticipants(As(bob), chat, s.DbContext, s.AvatarUrls))).Items, participant => participant.Profile.UserId == alice.Value).Profile.AvatarUrl);

		var messages = ResultAssert.Ok<GetChatMessagesResponse>(await Host.Send(s => new GetChatMessages(As(bob), chat, null, null, null, null, s.DbContext, s.AvatarUrls)));
		Assert.All(messages.Messages.Where(chatMessage => chatMessage.SenderId == alice), chatMessage => Assert.Equal(avatar, chatMessage.Sender.AvatarUrl));
		Assert.Equal(avatar, Profile(messages.Senders, alice).AvatarUrl);

		var pin = Assert.Single(ResultAssert.Ok<CursorPaginated<ChatMessagePinReadModel>>(
			await Host.Send(s => new GetPinnedMessages(As(bob), chat, null, null, null, s.DbContext, s.AvatarUrls))).Items);
		Assert.Equal(avatar, pin.Message.Sender.AvatarUrl);
	}

	private async Task<MyUserProfileReadModel> ChangeAvatar(UserId userId)
		=> ResultAssert.Ok<MyUserProfileReadModel>(
			await Host.Send(s => new ChangeMyUserProfileAvatar(As(userId), s.DbContext, s.AvatarStorage, s.AvatarUrls, s.TimeProvider, TestImages.AsFormFile(TestImages.Create(600, 400)))));

	private static UserProfileSummaryReadModel Profile(IEnumerable<UserProfileSummaryReadModel> profiles, UserId userId)
		=> Assert.Single(profiles, profile => profile.UserId == userId.Value);
}