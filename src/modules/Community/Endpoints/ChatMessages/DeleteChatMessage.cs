using Community.Database;
using Community.Database.Extensions;
using Community.Entities.Chats;
using Community.Realtime;
using Community.ValueObjects;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;

namespace Community.Endpoints.ChatMessages;

internal readonly record struct DeleteChatMessage(
	CurrentUser CurrentUser,
	[FromRoute] ChatId ChatId,
	[FromRoute] ChatMessageId MessageId,
	[FromServices] CommunityDbContext DbContext,
	[FromServices] TimeProvider TimeProvider,
	[FromServices] ChatRealtimeNotifier RealtimeNotifier
);

internal sealed class DeleteChatMessageEndpoint : IDeleteEndpoint
{
	public static EndpointGroup Group => EndpointGroups.ChatMessages;
	public static string Route => "messages/{messageId:long}";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces(StatusCodes.Status204NoContent)
		.RequireAuthorization()
		.ProducesError(400, "`ChatMessage.Invalid`")
		.ProducesError(401, "`UnauthorizedError`")
		.ProducesError(403, "`ChatMessage.Forbidden`, `Chat.ReadOnly`")
		.ProducesError(404, "`ChatMessage.NotFound`");

	public static async Task<IResult> Handle([AsParameters] DeleteChatMessage request, CancellationToken cancellationToken)
	{
		var (currentUser, chatId, messageId, dbContext, timeProvider, realtimeNotifier) = request;

		var participant = await dbContext.ChatParticipants
			.ActiveParticipant(chatId, currentUser.Id)
			.AsNoTracking()
			.FirstOrDefaultAsync(cancellationToken);

		if (participant is null)
			return new ErrorResult("ChatMessage.NotFound", "Chat message not found.", 404);

		var isReadOnly = await dbContext.Chats
			.ById(chatId)
			.ReadOnly(dbContext)
			.AnyAsync(cancellationToken);

		if (isReadOnly)
			return ChatWriteAccess.ReadOnlyError();

		var message = await dbContext.ChatMessages
			.InChat(chatId)
			.ById(messageId)
			.FirstOrDefaultAsync(cancellationToken);

		if (message is null)
			return new ErrorResult("ChatMessage.NotFound", "Chat message not found.", 404);

		var isAuthor = message.SenderId == currentUser.Id;
		var isAdmin = participant.Role == ChatParticipantRole.Admin;

		if (!isAuthor && !isAdmin)
			return new ErrorResult("ChatMessage.Forbidden", "You cannot delete this message.", 403);

		if (message.Type is ChatMessageType.Event)
			return new ErrorResult("ChatMessage.Invalid", "You cannot delete this message.", 400);

		if (message.DeletedAt is not null)
			return Results.NoContent();

		await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

		message.MarkAsDeleted(currentUser.Id, timeProvider);

		await dbContext.ChatMessagePins
			.InChat(chatId)
			.ByMessageId(messageId)
			.ExecuteDeleteAsync(cancellationToken);

		await dbContext.SaveChangesAsync(cancellationToken);
		await transaction.CommitAsync(cancellationToken);

		await realtimeNotifier.NotifyParticipants(chatId, RealtimeEvents.ChatMessageDeleted,
			new ChatMessageDeletedEvent(chatId, messageId, currentUser.Id, message.DeletedAt!.Value));

		return Results.NoContent();
	}
}
