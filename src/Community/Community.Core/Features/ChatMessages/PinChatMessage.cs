using Community.Core.Database;
using Community.Core.Database.Extensions;
using Community.Core.Entities.Chats;
using Community.Core.Realtime;
using Community.Core.ValueObjects;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Shared.Services;

namespace Community.Core.Features.ChatMessages;

internal readonly record struct PinChatMessage(
	CurrentUser CurrentUser,
	[FromRoute] ChatId ChatId,
	[FromRoute] ChatMessageId MessageId,
	[FromServices] CommunityDbContext DbContext,
	[FromServices] TimeProvider TimeProvider,
	[FromServices] ISnowflakeIdProvider IdProvider,
	[FromServices] ChatRealtimeNotifier RealtimeNotifier
);

internal sealed class PinChatMessageEndpoint : IPutEndpoint
{
	public static EndpointGroup Group => EndpointGroups.ChatMessages;
	public static string Route => "pins/{messageId:long}";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces(StatusCodes.Status204NoContent)
		.RequireAuthorization()
		.ProducesError(400, "`PinChatMessage.InvalidMessage`")
		.ProducesError(401, "`UnauthorizedError`")
		.ProducesError(403, "`PinChatMessage.Forbidden`, `PinChatMessage.LimitReached`, `Chat.ReadOnly`")
		.ProducesError(404, "`Chat.NotFound`, `ChatMessage.NotFound`");

	private const int MaxPins = 50;

	public static async Task<IResult> Handle([AsParameters] PinChatMessage request, CancellationToken cancellationToken)
	{
		var (currentUser, chatId, messageId, dbContext, timeProvider, idProvider, realtimeNotifier) = request;

		var participant = await dbContext.ChatParticipants
			.Where(ChatParticipantsQueries.IsActive(chatId, currentUser.Id))
			.Select(chatParticipant => new { chatParticipant.Role, chatParticipant.Chat!.Type })
			.FirstOrDefaultAsync(cancellationToken);

		if (participant is null)
			return new ErrorResult("Chat.NotFound", "Chat not found.", 404);

		if (await dbContext.IsChatReadOnly(chatId, cancellationToken))
			return ChatWriteAccess.ReadOnlyError();

		if (participant.Type != ChatType.Direct && participant.Role != ChatParticipantRole.Admin)
			return new ErrorResult("PinChatMessage.Forbidden", "You cannot pin messages.", 403);

		var message = await dbContext.ChatMessages
			.Where(chatMessage => chatMessage.ChatId == chatId && chatMessage.Id == messageId && chatMessage.DeletedAt == null)
			.Select(chatMessage => new { chatMessage.Type })
			.FirstOrDefaultAsync(cancellationToken);

		if (message is null)
			return new ErrorResult("ChatMessage.NotFound", "Chat message not found.", 404);

		if (message.Type == ChatMessageType.Event)
			return new ErrorResult("PinChatMessage.InvalidMessage", "Event message cannot be pinned.");

		var alreadyPinned = await dbContext.ChatMessagePins
			.AnyAsync(p => p.ChatId == chatId && p.MessageId == messageId, cancellationToken);

		if (alreadyPinned)
			return Results.NoContent();

		var count = await dbContext.ChatMessagePins.CountAsync(chatMessagePin => chatMessagePin.ChatId == chatId, cancellationToken);
		if (count >= MaxPins)
			return new ErrorResult("PinChatMessage.LimitReached", $"A chat can have at most {MaxPins} pins.", 403);

		var pin = ChatMessagePin.Create(chatId, messageId, pinnedById: currentUser.Id, timeProvider);
		var eventMessage = ChatMessage.PinnedEventMessage(pin, idProvider);

		await dbContext.ChatMessagePins.AddAsync(pin, cancellationToken);
		await dbContext.ChatMessages.AddAsync(eventMessage, cancellationToken);

		try
		{
			await dbContext.SaveChangesAsync(cancellationToken);
		}
		catch (DbUpdateException exception) when (exception.IsUniqueViolation())
		{
			// pinned concurrently - already notified by the other request
			dbContext.ChangeTracker.Clear();
			return Results.NoContent();
		}

		await realtimeNotifier.NotifyMessagePinned(chatId, messageId, eventMessage.Id);

		return Results.NoContent();
	}
}
