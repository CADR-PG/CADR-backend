using Community.Entities.Chats;
using Community.ValueObjects;
using Shared.ValueObjects;

namespace Community.Database.Extensions;

internal static class ChatParticipantsQueries
{
	public static IQueryable<ChatParticipant> InChat(this IQueryable<ChatParticipant> query, ChatId chatId)
		=> query.Where(participant => participant.ChatId == chatId);

	public static IQueryable<ChatParticipant> ByUserId(this IQueryable<ChatParticipant> query, UserId userId)
		=> query.Where(participant => participant.UserId == userId);

	public static IQueryable<ChatParticipant> ByUserIds(this IQueryable<ChatParticipant> query,
		IReadOnlyCollection<UserId> userIds)
		=> query.Where(participant => userIds.Contains(participant.UserId));

	public static IQueryable<ChatParticipant> Active(this IQueryable<ChatParticipant> query, ChatId chatId)
		=> query.InChat(chatId).Where(participant => participant.DeactivatedAt == null);

	public static IQueryable<ChatParticipant> ActiveParticipant(this IQueryable<ChatParticipant> query,
		ChatId chatId, UserId userId)
		=> query.Active(chatId).ByUserId(userId)
			.Where(participant => participant.Chat!.DeletedAt == null);

	public static IQueryable<ChatParticipant> InGroupChat(this IQueryable<ChatParticipant> query)
		=> query.Where(participant => participant.Chat!.Type == ChatType.Group);

	public static IQueryable<ChatParticipant> ExcludingUser(this IQueryable<ChatParticipant> query, UserId userId)
		=> query.Where(participant => participant.UserId != userId);

	public static IQueryable<ChatParticipant> Admins(this IQueryable<ChatParticipant> query)
		=> query.Where(participant => participant.Role == ChatParticipantRole.Admin);
}
