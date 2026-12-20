using Community.Database;
using Community.Database.Extensions;
using Community.Entities.Chats;
using Community.Models.Chats;
using Community.Realtime;
using Community.ValueObjects;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Shared.Services;

namespace Community.Endpoints.ChatMessages;

internal readonly record struct UnpinChatMessage(
	CurrentUser CurrentUser,
	[FromRoute] ChatId ChatId,
	[FromRoute] ChatMessageId MessageId,
	[FromServices] CommunityDbContext DbContext,
	[FromServices] ChatRealtimeNotifier RealtimeNotifier
);

internal sealed class UnpinChatMessageEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.ChatMessages;
	public static string Route => "pinned-messages/{messageId:long}/unpin";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces(StatusCodes.Status204NoContent)
		.RequireAuthorization()
		.ProducesError(401, "`UnauthorizedError`")
		.ProducesError(403, "`UnpinChatMessage.Forbidden`, `Chat.ReadOnly`")
		.ProducesError(404, "`Chat.NotFound`");

	public static async Task<IResult> Handle([AsParameters] UnpinChatMessage request, CancellationToken cancellationToken)
	{
		var (currentUser, chatId, messageId, dbContext, realtimeNotifier) = request;

		var participant = await dbContext.ChatParticipants
			.AsNoTracking()
			.ActiveParticipant(chatId, currentUser.Id)
			.Select(m => new { m.Role, m.Chat!.Type })
			.FirstOrDefaultAsync(cancellationToken);

		if (participant is null)
			return new ErrorResult("Chat.NotFound", "Chat not found.", 404);

		var isReadOnly = await dbContext.Chats
			.ById(chatId)
			.ReadOnly(dbContext)
			.AnyAsync(cancellationToken);

		if (isReadOnly)
			return ChatWriteAccess.ReadOnlyError();

		if (participant.Type != ChatType.Direct && participant.Role != ChatParticipantRole.Admin)
			return new ErrorResult("UnpinChatMessage.Forbidden", "You cannot unpin messages.", 403);

		var unpinned = await dbContext.ChatMessagePins
			.InChat(chatId)
			.ByMessageId(messageId)
			.ExecuteDeleteAsync(cancellationToken);

		if (unpinned > 0)
		{
			await realtimeNotifier.NotifyParticipants(chatId, RealtimeEvents.ChatMessageUnpinned,
				new ChatMessageUnpinnedEvent(chatId, messageId, currentUser.Id));
		}

		return Results.NoContent();
	}
}
