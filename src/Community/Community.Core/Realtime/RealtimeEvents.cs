using Community.Core.Models.Chats;
using Community.Core.ValueObjects;
using Shared.ValueObjects;

namespace Community.Core.Realtime;

/// <summary>SSE event types sent through <c>GET /community/events</c>.</summary>
internal static class RealtimeEvents
{
	/// <summary>First event of every connection - the client can (re)synchronize its state through the REST API.</summary>
	public const string Ready = "ready";

	/// <summary>Sent periodically to keep idle connections open (proxies and load balancers close silent connections).</summary>
	public const string Heartbeat = "heartbeat";

	/// <summary>A direct chat was created - <see cref="ChatReadModel" /> of the recipient.</summary>
	public const string ChatCreated = "chat.created";

	/// <summary>The recipient joined a group chat (created it, was added or re-added) - <see cref="ChatReadModel" /> of the recipient.</summary>
	public const string ChatJoined = "chat.joined";

	public const string ChatMessageCreated = "chat.message.created";
	public const string ChatMessageUpdated = "chat.message.updated";
	public const string ChatMessageDeleted = "chat.message.deleted";
	public const string ChatMessagePinned = "chat.message.pinned";
	public const string ChatMessageUnpinned = "chat.message.unpinned";
	public const string ChatReadState = "chat.read-state";
}

/// <param name="ClientMessageId">Lets the sender's clients replace the optimistically rendered message.</param>
internal sealed record ChatMessageCreatedEvent(ChatId ChatId, Guid? ClientMessageId, ChatMessageReadModel Message);

internal sealed record ChatMessageUpdatedEvent(ChatId ChatId, ChatMessageReadModel Message);

internal sealed record ChatMessageDeletedEvent(ChatId ChatId, ChatMessageId MessageId, UserId DeletedBy, DateTimeOffset DeletedAt);

/// <param name="EventMessage">Chat event message ("message pinned") added to the chat together with the pin.</param>
internal sealed record ChatMessagePinnedEvent(ChatId ChatId, ChatMessagePinReadModel Pin, ChatMessageReadModel EventMessage);

internal sealed record ChatMessageUnpinnedEvent(ChatId ChatId, ChatMessageId MessageId, UserId UnpinnedBy);

internal sealed record ChatReadStateChangedEvent(ChatId ChatId, ChatParticipantReadStateReadModel ReadState);