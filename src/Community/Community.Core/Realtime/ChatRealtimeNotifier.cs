using Community.Core.Avatars;
using Community.Core.Database;
using Community.Core.Database.Extensions;
using Community.Core.Models.Chats;
using Community.Core.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Shared.ValueObjects;

namespace Community.Core.Realtime;

/// <summary>
/// Real-time notifications of chats. Call after the changes are committed - best effort: failures are logged and never thrown,
/// because the request has already succeeded (the client resynchronizes after reconnecting).
/// </summary>
/// <remarks>
/// Queries run without the request cancellation token - other participants are notified even if the author
/// has disconnected right after the change.
/// </remarks>
internal sealed class ChatRealtimeNotifier(
	CommunityDbContext dbContext,
	IRealtimePublisher publisher,
	ILogger<ChatRealtimeNotifier> logger,
	AvatarUrls avatarUrls
)
{
	/// <summary>Notifies all active participants of the chat (including the author - for their other tabs and devices).</summary>
	public Task NotifyParticipants<TPayload>(ChatId chatId, string eventName, TPayload payload)
		=> Run(eventName, () => PublishToParticipants(chatId, eventName, payload));

	public Task NotifyMessagePinned(ChatId chatId, ChatMessageId messageId, ChatMessageId eventMessageId)
		=> Run(RealtimeEvents.ChatMessagePinned, async () =>
		{
			var pin = await dbContext.ChatMessagePins
				.AsNoTracking()
				.Where(chatMessagePin => chatMessagePin.ChatId == chatId && chatMessagePin.MessageId == messageId)
				.Select(ChatMessagePinReadModel.GetMappingExpression(avatarUrls))
				.FirstOrDefaultAsync();

			var eventMessage = await dbContext.ChatMessages
				.AsNoTracking()
				.Where(chatMessage => chatMessage.Id == eventMessageId)
				.Select(ChatMessageReadModel.GetMappingExpression(avatarUrls))
				.FirstOrDefaultAsync();

			// unpinned or deleted in the meantime
			if (pin is null || eventMessage is null) return;

			await PublishToParticipants(chatId, RealtimeEvents.ChatMessagePinned, new ChatMessagePinnedEvent(chatId, pin, eventMessage));
		});

	/// <summary>
	/// Sends every user its own <see cref="ChatReadModel" /> - the counterpart, read state and unread count depend on the viewer.
	/// </summary>
	public Task NotifyEachWithChat(ChatId chatId, string eventName, IEnumerable<UserId> userIds)
		=> Run(eventName, async () =>
		{
			foreach (var userId in userIds.Distinct())
			{
				var chat = await dbContext.Chats
					.AsNoTracking()
					.Where(chat => chat.Id == chatId)
					.Select(ChatReadModel.GetMappingExpression(userId, dbContext, avatarUrls))
					.FirstOrDefaultAsync();

				if (chat is not null)
					await publisher.Publish([userId], eventName, chat);
			}
		});

	private async Task PublishToParticipants<TPayload>(ChatId chatId, string eventName, TPayload payload)
	{
		var participantIds = await dbContext.ChatParticipants
			.AsNoTracking()
			.Active(chatId)
			.Select(participant => participant.UserId)
			.ToListAsync();

		await publisher.Publish(participantIds, eventName, payload);
	}

	private async Task Run(string eventName, Func<Task> notify)
	{
		try
		{
			await notify();
		}
#pragma warning disable CA1031 // best effort - the changes are already committed, the response must not fail
		catch (Exception exception)
#pragma warning restore CA1031
		{
			logger.LogWarning(exception, "Failed to send real-time notification `{Event}`.", eventName);
		}
	}
}