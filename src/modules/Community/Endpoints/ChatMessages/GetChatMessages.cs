using Community.Avatars;
using Community.Database;
using Community.Database.Extensions;
using Community.Models.Chats;
using Community.Models.Profiles;
using Community.ValueObjects;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;

namespace Community.Endpoints.ChatMessages;

internal readonly record struct GetChatMessages(
	CurrentUser CurrentUser,
	[FromRoute] ChatId ChatId,
	[FromQuery] string? SearchPhrase,
	[FromQuery] ChatMessageId? Around,
	[FromQuery] ChatMessageId? Before,
	[FromQuery] ChatMessageId? After,
	[FromServices] CommunityDbContext DbContext,
	[FromServices] AvatarUrls AvatarUrls,
	[FromQuery] int? Limit = 50
);

internal sealed record GetChatMessagesResponse(
	IReadOnlyList<ChatMessageReadModel> Messages,
	IReadOnlyList<UserProfileSummaryReadModel> Senders
);

internal sealed class GetChatMessagesEndpoint : IGetEndpoint
{
	public static EndpointGroup Group => EndpointGroups.ChatMessages;
	public static string Route => "messages";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces<GetChatMessagesResponse>()
		.RequireAuthorization()
		.ProducesError(400, "`Messages.InvalidCursor`")
		.ProducesError(401, "`UnauthorizedError`")
		.ProducesError(404, "`Chat.NotFound`");

	private const int DefaultLimit = 50;
	private const int MaxLimit = 100;

	public static async Task<IResult> Handle([AsParameters] GetChatMessages request, CancellationToken cancellationToken)
	{
		var (currentUser, chatId, searchPhrase, around, before, after, dbContext, avatarUrls, limitParam) = request;
		var limit = Math.Clamp(limitParam ?? DefaultLimit, 1, MaxLimit);

		var cursorsCount = (around is not null ? 1 : 0)
			+ (before is not null ? 1 : 0)
			+ (after is not null ? 1 : 0);

		if (cursorsCount > 1)
			return new ErrorResult("Messages.InvalidCursor", "Use only one of: around, before, after.");

		var isActiveParticipant = await dbContext.ChatParticipants
			.ActiveParticipant(chatId, currentUser.Id)
			.AnyAsync(cancellationToken);

		if (!isActiveParticipant)
			return new ErrorResult("Chat.NotFound", "Chat not found.", 404);

		var baseDbQuery = dbContext.ChatMessages
			.AsNoTracking()
			.InChat(chatId)
			.Search(searchPhrase);

		List<ChatMessageReadModel> messages;

		if (around is { } aroundId)
		{
			var newerCount = limit / 2;
			var olderCount = limit - newerCount;

			var older = await baseDbQuery
				.AtOrBefore(aroundId)
				.OrderByDescending(m => m.Id)
				.Take(olderCount)
				.Select(ChatMessageReadModel.GetMappingExpression(avatarUrls))
				.ToListAsync(cancellationToken);

			var newer = await baseDbQuery
				.After(aroundId)
				.OrderBy(m => m.Id)
				.Take(newerCount)
				.Select(ChatMessageReadModel.GetMappingExpression(avatarUrls))
				.ToListAsync(cancellationToken);

			newer.Reverse();
			messages = [.. newer, .. older];
		}
		else if (after is { } afterId)
		{
			messages = await baseDbQuery
				.After(afterId)
				.OrderBy(m => m.Id)
				.Take(limit)
				.Select(ChatMessageReadModel.GetMappingExpression(avatarUrls))
				.ToListAsync(cancellationToken);

			messages.Reverse();
		}
		else
		{
			if (before is { } beforeId)
				baseDbQuery = baseDbQuery.Before(beforeId);

			messages = await baseDbQuery
				.OrderByDescending(m => m.Id)
				.Take(limit)
				.Select(ChatMessageReadModel.GetMappingExpression(avatarUrls))
				.ToListAsync(cancellationToken);
		}

		var senderIds = messages
			.Select(m => m.SenderId)
			.Distinct()
			.ToList();

		var senders = senderIds.Count > 0
			? await dbContext.ChatParticipants
				.AsNoTracking()
				.InChat(chatId)
				.ByUserIds(senderIds)
				.Select(participant => new UserProfileSummaryReadModel
				{
					UserId = participant.UserId,
					Name = participant.Name ?? participant.UserProfile!.Name,
					AvatarUrl = AvatarUrls.Get(avatarUrls.Container, participant.UserId, participant.UserProfile!.HasAvatar, participant.UserProfile!.AvatarChangedAt)
				})
				.ToListAsync(cancellationToken)
			: [];

		return Results.Ok(new GetChatMessagesResponse(messages, senders));
	}
}
