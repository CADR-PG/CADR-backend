using Community.Core.Database;
using Community.Core.Database.Extensions;
using Community.Core.Models.Chats;
using Community.Core.ValueObjects;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Shared.Services;

namespace Community.Core.Features.Chats;

internal readonly record struct GetChatReadStates(
	CurrentUser CurrentUser,
	[FromRoute] ChatId ChatId,
	[FromServices] CommunityDbContext DbContext
);

internal sealed class GetChatReadStatesEndpoint : IGetEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Chats;
	public static string Route => "{chatId:long}/read-states";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces<Listed<ChatParticipantReadStateReadModel>>()
		.RequireAuthorization()
		.ProducesError(401, "`UnauthorizedError`")
		.ProducesError(404, "`Chat.NotFound`");

	public static async Task<IResult> Handle([AsParameters] GetChatReadStates request, CancellationToken cancellationToken)
	{
		var (currentUser, chatId, dbContext) = request;

		var isParticipant = await dbContext.ChatParticipants
			.Where(ChatParticipantsQueries.IsActive(chatId, currentUser.Id))
			.AnyAsync(cancellationToken);

		if (!isParticipant)
			return new ErrorResult("Chat.NotFound", "Chat with given ID does not exists!", 404);

		var finalDbQuery = dbContext.ChatParticipants
			.AsNoTracking()
			.Active(chatId)
			.Select(ChatParticipantReadStateReadModel.MappingExpression);

		var response = await Listed.Create(finalDbQuery, cancellationToken);
		return Results.Ok(response);
	}
}
