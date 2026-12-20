using Community.Core.Entities.Chats;
using Community.Core.Features.ChatMessages;
using Community.Core.Features.ChatParticipants;
using Community.Core.Features.Chats;
using Community.Core.Models.Chats;
using Community.Core.Realtime;
using Community.Core.ValueObjects;
using Community.Tests.Infrastructure;
using Shared.ValueObjects;

namespace Community.Tests.Integration;

/// <summary>Real-time notifications published by the chat requests - who receives them and what they carry.</summary>
public sealed class RealtimeNotificationTests(PostgresFixture postgres) : IntegrationTest(postgres)
{
	private UserId _alice;
	private UserId _bob;
	private ChatId _chat;

	private async Task GivenDirectChat()
	{
		_alice = await Host.CreateUser("Alice");
		_bob = await Host.CreateUser("Bob");
		await MakeFriends(_alice, _bob);
		_chat = await StartDirectChat(_alice, _bob);
		Host.Realtime.Clear();
	}

	private static void AssertRecipients(IEnumerable<UserId> expected, IEnumerable<UserId> actual)
		=> Assert.Equal(expected.Select(userId => userId.Value).Order(), actual.Select(userId => userId.Value).Order());

	[Fact]
	public async Task SendingMessageNotifiesAllParticipantsWithMessageAndSender()
	{
		await GivenDirectChat();
		var clientMessageId = Guid.NewGuid();

		var message = ResultAssert.Created<ChatMessageReadModel>(
			await Host.Send(s => new SendChatMessage(As(_alice), _chat, new SendChatMessage.Body(clientMessageId, "hello", null), s.DbContext, s.IdProvider, s.TimeProvider, s.RealtimeNotifier, s.AvatarUrls)));

		var (recipients, payload) = Host.Realtime.Single<ChatMessageCreatedEvent>(RealtimeEvents.ChatMessageCreated);
		AssertRecipients([_alice, _bob], recipients);
		Assert.Equal(_chat, payload.ChatId);
		Assert.Equal(clientMessageId, payload.ClientMessageId);
		Assert.Equal(message.Id, payload.Message.Id);
		Assert.Equal("hello", payload.Message.Content);
		Assert.Equal(_alice.Value, payload.Message.Sender.UserId);
		Assert.Equal("Alice.tester", payload.Message.Sender.Name);
	}

	[Fact]
	public async Task ResendingWithSameClientMessageIdDoesNotNotifyAgain()
	{
		await GivenDirectChat();
		var body = new SendChatMessage.Body(Guid.NewGuid(), "hello", null);

		ResultAssert.Created<ChatMessageReadModel>(await Host.Send(s => new SendChatMessage(As(_alice), _chat, body, s.DbContext, s.IdProvider, s.TimeProvider, s.RealtimeNotifier, s.AvatarUrls)));
		ResultAssert.Ok<ChatMessageReadModel>(await Host.Send(s => new SendChatMessage(As(_alice), _chat, body, s.DbContext, s.IdProvider, s.TimeProvider, s.RealtimeNotifier, s.AvatarUrls)));

		Assert.Single(Host.Realtime.OfEvent(RealtimeEvents.ChatMessageCreated));
	}

	[Fact]
	public async Task RejectedMessageDoesNotNotify()
	{
		await GivenDirectChat();

		ResultAssert.Error(await Host.Send(s => new SendChatMessage(As(_alice), _chat, new SendChatMessage.Body(Guid.NewGuid(), "  ", null), s.DbContext, s.IdProvider, s.TimeProvider, s.RealtimeNotifier, s.AvatarUrls)),
			"Message.EmptyContent", 400);

		Assert.Empty(Host.Realtime.Published);
	}

	[Fact]
	public async Task EditingMessageNotifiesParticipantsWithUpdatedMessage()
	{
		await GivenDirectChat();
		var message = await SendMessage(_alice, _chat);
		Host.Realtime.Clear();

		ResultAssert.Ok<ChatMessageReadModel>(await Host.Send(s => new EditChatMessage(As(_alice), _chat, message.Id, new EditChatMessage.Body("fixed"), s.DbContext, s.TimeProvider, s.RealtimeNotifier, s.AvatarUrls)));

		var (recipients, payload) = Host.Realtime.Single<ChatMessageUpdatedEvent>(RealtimeEvents.ChatMessageUpdated);
		AssertRecipients([_alice, _bob], recipients);
		Assert.Equal(message.Id, payload.Message.Id);
		Assert.Equal("fixed", payload.Message.Content);
		Assert.NotNull(payload.Message.EditedAt);
		Assert.Equal(_alice.Value, payload.Message.Sender.UserId);
	}

	[Fact]
	public async Task DeletingMessageNotifiesParticipantsOnce()
	{
		await GivenDirectChat();
		var message = await SendMessage(_alice, _chat);
		Host.Realtime.Clear();

		ResultAssert.NoContent(await Host.Send(s => new DeleteChatMessage(As(_alice), _chat, message.Id, s.DbContext, s.TimeProvider, s.RealtimeNotifier)));
		ResultAssert.NoContent(await Host.Send(s => new DeleteChatMessage(As(_alice), _chat, message.Id, s.DbContext, s.TimeProvider, s.RealtimeNotifier)));

		var (recipients, payload) = Host.Realtime.Single<ChatMessageDeletedEvent>(RealtimeEvents.ChatMessageDeleted);
		AssertRecipients([_alice, _bob], recipients);
		Assert.Equal(new ChatMessageDeletedEvent(_chat, message.Id, _alice, Host.Clock.GetUtcNow()), payload);
	}

	[Fact]
	public async Task PinningNotifiesParticipantsWithPinAndEventMessageOnce()
	{
		await GivenDirectChat();
		var message = await SendMessage(_alice, _chat);
		Host.Realtime.Clear();

		ResultAssert.NoContent(await Host.Send(s => new PinChatMessage(As(_bob), _chat, message.Id, s.DbContext, s.TimeProvider, s.IdProvider, s.RealtimeNotifier)));
		ResultAssert.NoContent(await Host.Send(s => new PinChatMessage(As(_bob), _chat, message.Id, s.DbContext, s.TimeProvider, s.IdProvider, s.RealtimeNotifier)));

		var (recipients, payload) = Host.Realtime.Single<ChatMessagePinnedEvent>(RealtimeEvents.ChatMessagePinned);
		AssertRecipients([_alice, _bob], recipients);
		Assert.Equal(_chat, payload.ChatId);
		Assert.Equal(_bob, payload.Pin.PinnedBy);
		Assert.Equal(message.Id, payload.Pin.Message.Id);
		Assert.Equal(_alice.Value, payload.Pin.Message.Sender.UserId);
		Assert.Equal(ChatMessageType.Event, payload.EventMessage.Type);
		Assert.Equal(ChatMessageEventType.MessagePinned, payload.EventMessage.EventType);
		Assert.Equal(_bob.Value, payload.EventMessage.Sender.UserId);
		Assert.Equal(message.Id, payload.EventMessage.ReferencedMessage?.Id);
	}

	[Fact]
	public async Task UnpinningNotifiesParticipantsOnlyWhenMessageWasPinned()
	{
		await GivenDirectChat();
		var message = await SendMessage(_alice, _chat);
		ResultAssert.NoContent(await Host.Send(s => new PinChatMessage(As(_bob), _chat, message.Id, s.DbContext, s.TimeProvider, s.IdProvider, s.RealtimeNotifier)));
		Host.Realtime.Clear();

		ResultAssert.NoContent(await Host.Send(s => new UnpinChatMessage(As(_alice), _chat, message.Id, s.DbContext, s.RealtimeNotifier)));
		ResultAssert.NoContent(await Host.Send(s => new UnpinChatMessage(As(_alice), _chat, message.Id, s.DbContext, s.RealtimeNotifier)));

		var (recipients, payload) = Host.Realtime.Single<ChatMessageUnpinnedEvent>(RealtimeEvents.ChatMessageUnpinned);
		AssertRecipients([_alice, _bob], recipients);
		Assert.Equal(new ChatMessageUnpinnedEvent(_chat, message.Id, _alice), payload);
	}

	[Fact]
	public async Task MarkingAsReadNotifiesParticipantsOnlyWhenReadStateMovesForward()
	{
		await GivenDirectChat();
		var first = await SendMessage(_alice, _chat);
		var second = await SendMessage(_alice, _chat);
		Host.Realtime.Clear();

		ResultAssert.NoContent(await Host.Send(s => new MarkChatAsRead(As(_bob), _chat, new MarkChatAsRead.Body(second.Id), s.DbContext, s.TimeProvider, s.RealtimeNotifier)));
		ResultAssert.NoContent(await Host.Send(s => new MarkChatAsRead(As(_bob), _chat, new MarkChatAsRead.Body(first.Id), s.DbContext, s.TimeProvider, s.RealtimeNotifier)));

		var (recipients, payload) = Host.Realtime.Single<ChatReadStateChangedEvent>(RealtimeEvents.ChatReadState);
		AssertRecipients([_alice, _bob], recipients);
		Assert.Equal(_chat, payload.ChatId);
		Assert.Equal(_bob, payload.ReadState.ParticipantId);
		Assert.Equal(second.Id, payload.ReadState.LastReadMessageId);
		Assert.Equal(Host.Clock.GetUtcNow(), payload.ReadState.LastMessageReadAt);
	}

	[Fact]
	public async Task StartingDirectChatNotifiesBothUsersWithTheirOwnViewOnce()
	{
		var alice = await Host.CreateUser("Alice");
		var bob = await Host.CreateUser("Bob");
		await MakeFriends(alice, bob);

		var chat = await StartDirectChat(alice, bob);
		await StartDirectChat(bob, alice);

		var notifications = Host.Realtime.OfEvent(RealtimeEvents.ChatCreated);
		Assert.Equal(2, notifications.Count);
		Assert.All(notifications, notification => Assert.Equal(chat, Assert.IsType<ChatReadModel>(notification.Payload).Id));
		Assert.Equal(bob.Value, CounterpartFor(alice));
		Assert.Equal(alice.Value, CounterpartFor(bob));

		Guid? CounterpartFor(UserId userId) => notifications
			.Where(notification => notification.RecipientIds.SequenceEqual([userId]))
			.Select(notification => ((ChatReadModel)notification.Payload!).Counterpart?.UserId)
			.Single();
	}

	[Fact]
	public async Task CreatingGroupNotifiesOwnerAndMembersWithJoinedChat()
	{
		var owner = await Host.CreateUser("Owner");
		var member = await Host.CreateUser("Member");

		var chat = await CreateGroup(owner, member);

		var notifications = Host.Realtime.OfEvent(RealtimeEvents.ChatJoined);
		AssertRecipients([owner, member], notifications.Select(notification => Assert.Single(notification.RecipientIds)));
		Assert.All(notifications, notification => Assert.Equal(chat, Assert.IsType<ChatReadModel>(notification.Payload).Id));
	}

	[Fact]
	public async Task AddingMembersNotifiesOnlyJoinedMembers()
	{
		var owner = await Host.CreateUser("Owner");
		var member = await Host.CreateUser("Member");
		var newcomer = await Host.CreateUser("Newcomer");
		var returning = await Host.CreateUser("Returning");
		var chat = await CreateGroup(owner, member, returning);
		ResultAssert.NoContent(await Host.Send(s => new LeaveGroupChat(As(returning), chat, s.DbContext, s.TimeProvider)));
		Host.Realtime.Clear();

		await Host.Send(s => new AddGroupChatMembers(As(owner), chat, new AddGroupChatMembers.Body([newcomer, returning, member]), s.DbContext, s.TimeProvider, s.RealtimeNotifier, s.AvatarUrls));

		var notifications = Host.Realtime.OfEvent(RealtimeEvents.ChatJoined);
		AssertRecipients([newcomer, returning], notifications.Select(notification => Assert.Single(notification.RecipientIds)));
		Assert.All(notifications, notification => Assert.Equal(chat, Assert.IsType<ChatReadModel>(notification.Payload).Id));
	}

	[Fact]
	public async Task MembersWhoLeftGroupAreNotNotified()
	{
		var owner = await Host.CreateUser("Owner");
		var member = await Host.CreateUser("Member");
		var leaver = await Host.CreateUser("Leaver");
		var chat = await CreateGroup(owner, member, leaver);
		ResultAssert.NoContent(await Host.Send(s => new LeaveGroupChat(As(leaver), chat, s.DbContext, s.TimeProvider)));
		Host.Realtime.Clear();

		await SendMessage(member, chat);

		var (recipients, _) = Host.Realtime.Single<ChatMessageCreatedEvent>(RealtimeEvents.ChatMessageCreated);
		AssertRecipients([owner, member], recipients);
	}
}