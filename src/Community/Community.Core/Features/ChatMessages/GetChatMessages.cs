using Community.Core.Avatars;
using Community.Core.Database;
using Community.Core.Database.Extensions;
using Community.Core.Models.Chats;
using Community.Core.Models.Profiles;
using Community.Core.ValueObjects;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;

namespace Community.Core.Features.ChatMessages;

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
			.Where(ChatParticipantsQueries.IsActive(chatId, currentUser.Id))
			.AnyAsync(cancellationToken);

		if (!isActiveParticipant)
			return new ErrorResult("Chat.NotFound", "Chat not found.", 404);

		var baseDbQuery = dbContext.ChatMessages
			.AsNoTracking()
			.Where(m => m.ChatId == chatId);

		if (!string.IsNullOrWhiteSpace(searchPhrase))
		{
			var pattern = LikePattern.Contains(searchPhrase);
			baseDbQuery = baseDbQuery.Where(m => m.DeletedAt == null && EF.Functions.ILike(m.Content!, pattern, LikePattern.EscapeCharacter));
		}

		List<ChatMessageReadModel> messages;

		if (around is { } aroundId)
		{
			var newerCount = limit / 2;
			var olderCount = limit - newerCount;

			var older = await baseDbQuery
				.Where(m => m.Id <= aroundId)
				.OrderByDescending(m => m.Id)
				.Take(olderCount)
				.Select(ChatMessageReadModel.GetMappingExpression(avatarUrls))
				.ToListAsync(cancellationToken);

			var newer = await baseDbQuery
				.Where(m => m.Id > aroundId)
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
				.Where(m => m.Id > afterId)
				.OrderBy(m => m.Id)
				.Take(limit)
				.Select(ChatMessageReadModel.GetMappingExpression(avatarUrls))
				.ToListAsync(cancellationToken);

			messages.Reverse();
		}
		else
		{
			if (before is { } beforeId)
				baseDbQuery = baseDbQuery.Where(m => m.Id < beforeId);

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
				.Where(participant => participant.ChatId == chatId && senderIds.Contains(participant.UserId))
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
