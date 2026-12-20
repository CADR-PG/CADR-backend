using Community.Core.Avatars;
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

namespace Community.Core.Features.ChatParticipants;

internal readonly record struct GetChatParticipants(
	CurrentUser CurrentUser,
	[FromRoute] ChatId ChatId,
	[FromServices] CommunityDbContext DbContext,
	[FromServices] AvatarUrls AvatarUrls
);

internal sealed class GetChatParticipantsEndpoint : IGetEndpoint
{
	public static EndpointGroup Group => EndpointGroups.ChatParticipants;
	public static string Route => string.Empty;

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces<Listed<ChatParticipantReadModel>>()
		.RequireAuthorization()
		.ProducesError(401, "`UnauthorizedError`")
		.ProducesError(404, "`Chat.NotFound`");

	public static async Task<IResult> Handle([AsParameters] GetChatParticipants request, CancellationToken cancellationToken)
	{
		var (currentUser, chatId, dbContext, avatarUrls) = request;

		var isParticipant = await dbContext.ChatParticipants
			.Where(ChatParticipantsQueries.IsActive(chatId, currentUser.Id))
			.AnyAsync(cancellationToken);

		if (!isParticipant)
			return new ErrorResult("Chat.NotFound", "Chat with given ID does not exist.", 404);

		var finalDbQuery = dbContext.ChatParticipants
			.AsNoTracking()
			.Active(chatId)
			.OrderBy(participant => participant.JoinedAt)
			.Select(ChatParticipantReadModel.GetMappingExpression(avatarUrls));

		var response = await Listed.Create(finalDbQuery, cancellationToken);
		return Results.Ok(response);
	}
}
