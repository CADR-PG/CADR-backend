using Community.Core.Database;
using Community.Core.Database.Extensions;
using Community.Core.Models.Chats;
using Community.Core.Realtime;
using Community.Core.ValueObjects;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Shared.Endpoints.Validation;
using System.ComponentModel.DataAnnotations;

namespace Community.Core.Features.Chats;

internal readonly record struct MarkChatAsRead(
	CurrentUser CurrentUser,
	[FromRoute] ChatId ChatId,
	MarkChatAsRead.Body Payload,
	[FromServices] CommunityDbContext DbContext,
	[FromServices] TimeProvider TimeProvider,
	[FromServices] ChatRealtimeNotifier RealtimeNotifier
)
{
	internal sealed record Body([property: Required] ChatMessageId? MessageId);
}

internal sealed class MarkChatAsReadEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Chats;
	public static string Route => "{chatId:long}/read";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.AddDataAnnotationsValidation<MarkChatAsRead.Body>()
		.Produces(StatusCodes.Status204NoContent)
		.RequireAuthorization()
		.ProducesError(400, "`ValidationError`")
		.ProducesError(401, "`UnauthorizedError`")
		.ProducesError(404, "`Chat.NotFound`, `ChatMessage.NotFound`");

	public static async Task<IResult> Handle([AsParameters] MarkChatAsRead request, CancellationToken cancellationToken)
	{
		var (currentUser, chatId, payload, dbContext, timeProvider, realtimeNotifier) = request;
		var messageId = payload.MessageId!.Value;

		var participant = await dbContext.ChatParticipants
			.Where(ChatParticipantsQueries.IsActive(chatId, currentUser.Id))
			.FirstOrDefaultAsync(cancellationToken);

		if (participant is null)
			return new ErrorResult("Chat.NotFound", "Chat not found.", 404);

		var messageExists = await dbContext.ChatMessages
			.AnyAsync(message => message.ChatId == chatId && message.Id == messageId, cancellationToken);

		if (!messageExists)
			return new ErrorResult("ChatMessage.NotFound", "Chat message not found.", 404);

		if (!participant.MarkAsRead(messageId, timeProvider))
			return Results.NoContent();

		await dbContext.SaveChangesAsync(cancellationToken);

		await realtimeNotifier.NotifyParticipants(chatId, RealtimeEvents.ChatReadState, new ChatReadStateChangedEvent(chatId,
			new ChatParticipantReadStateReadModel
			{
				ParticipantId = participant.UserId,
				LastReadMessageId = participant.LastReadMessageId,
				LastMessageReadAt = participant.LastMessageReadAt
			}));

		return Results.NoContent();
	}
}
