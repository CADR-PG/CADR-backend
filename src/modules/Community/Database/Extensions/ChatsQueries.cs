using Community.Entities.Chats;
using Community.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Shared.Database;
using Shared.ValueObjects;

namespace Community.Database.Extensions;

internal static class ChatsQueries
{
	public static IQueryable<Chat> ById(this IQueryable<Chat> query, ChatId chatId)
		=> query.Where(chat => chat.Id == chatId);

	public static IQueryable<Chat> AccessibleBy(this IQueryable<Chat> query, UserId userId)
		=> query.Where(chat => chat.DeletedAt == null
			&& chat.Participants.Any(participant => participant.UserId == userId && participant.DeactivatedAt == null));

	public static IQueryable<Chat> DirectBetween(this IQueryable<Chat> query, UserId lowerUserId, UserId higherUserId)
		=> query.Where(chat => chat.Type == ChatType.Direct
			&& chat.DirectChatLowerUserId == lowerUserId
			&& chat.DirectChatHigherUserId == higherUserId);

	public static IQueryable<Chat> ReadOnly(this IQueryable<Chat> query, CommunityDbContext dbContext)
		=> query.Where(chat => chat.Type == ChatType.Direct
			&& (!dbContext.Friendships.Any(friendship =>
				friendship.LowerUserId == chat.DirectChatLowerUserId!.Value
				&& friendship.HigherUserId == chat.DirectChatHigherUserId!.Value)
			|| dbContext.UserBlocks.Any(userBlock =>
				(userBlock.BlockerId == chat.DirectChatLowerUserId!.Value && userBlock.BlockedId == chat.DirectChatHigherUserId!.Value)
				|| (userBlock.BlockerId == chat.DirectChatHigherUserId!.Value && userBlock.BlockedId == chat.DirectChatLowerUserId!.Value))));

	public static IQueryable<Chat> FilterBy(this IQueryable<Chat> query, string? searchPhrase, UserId chatParticipantId)
	{
		if (string.IsNullOrWhiteSpace(searchPhrase)) return query;

		return query.Where(chat =>
			(chat.Name != null && EF.Functions.ContainsIgnoreCase(chat.Name, searchPhrase))
			|| chat.Participants.Any(participant => participant.UserId != chatParticipantId
				&& participant.DeactivatedAt == null
				&& ((participant.Name != null && EF.Functions.ContainsIgnoreCase(participant.Name, searchPhrase))
					|| EF.Functions.ContainsIgnoreCase(participant.UserProfile!.Name, searchPhrase))));
	}

	public static IOrderedQueryable<Chat> OrderByLastActivity(this IQueryable<Chat> query)
		=> query.OrderByDescending(chat => chat.Messages.Max(message => (DateTimeOffset?)message.SentAt) ?? chat.CreatedAt)
			.ThenByDescending(chat => chat.Id);
}
