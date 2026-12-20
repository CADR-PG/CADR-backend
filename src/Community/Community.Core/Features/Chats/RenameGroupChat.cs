using Community.Core.Database;
using Community.Core.Database.Configurations;
using Community.Core.Database.Extensions;
using Community.Core.Entities.Chats;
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

internal readonly record struct RenameGroupChat(
	CurrentUser CurrentUser,
	[FromRoute] ChatId ChatId,
	RenameGroupChat.Body Payload,
	[FromServices] CommunityDbContext DbContext
)
{
	internal sealed record Body([property: Required][property: MaxLength(ChatConfiguration.MaxNameLength)] string Name);
}

internal sealed class RenameGroupChatEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.GroupChats;
	public static string Route => "{chatId:long}/rename";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.AddDataAnnotationsValidation<RenameGroupChat.Body>()
		.Produces(StatusCodes.Status204NoContent)
		.RequireAuthorization()
		.ProducesError(400, "`ValidationError`, `GroupChat.InvalidName`")
		.ProducesError(401, "`UnauthorizedError`")
		.ProducesError(404, "`GroupChat.NotFound`");

	public static async Task<IResult> Handle([AsParameters] RenameGroupChat request, CancellationToken cancellationToken)
	{
		var (currentUser, chatId, payload, dbContext) = request;

		var name = payload.Name.Trim();
		if (name.Length == 0)
			return new ErrorResult("GroupChat.InvalidName",
				$"Group name must be between 1 and {ChatConfiguration.MaxNameLength} characters.");

		var chat = await dbContext.ChatParticipants
			.Where(ChatParticipantsQueries.IsActive(chatId, currentUser.Id))
			.Where(participant => participant.Chat!.Type == ChatType.Group)
			.Select(participant => participant.Chat!)
			.FirstOrDefaultAsync(cancellationToken);

		if (chat is null)
			return new ErrorResult("GroupChat.NotFound", "Chat with given ID does not exist.", 404);

		chat.ChangeName(name);
		await dbContext.SaveChangesAsync(cancellationToken);

		return Results.NoContent();
	}
}
