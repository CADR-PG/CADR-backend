using Community.Entities.UserProfiles;
using Community.Entities.UserSettings;
using Community.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Shared.Database;
using Shared.ValueObjects;

namespace Community.Database.Extensions;

internal static class UserProfilesQueries
{
	public static IQueryable<UserProfile> ByUserId(this IQueryable<UserProfile> query, UserId userId)
		=> query.Where(profile => profile.UserId == userId);

	public static IQueryable<UserProfile> ByUserIds(this IQueryable<UserProfile> query, IReadOnlyCollection<UserId> userIds)
		=> query.Where(profile => userIds.Contains(profile.UserId));

	public static IQueryable<UserProfile> VisibleTo(this IQueryable<UserProfile> query,
		CommunityDbContext dbContext, UserId currentUserId)
		=> query.Where(userProfile => userProfile.UserId != currentUserId)
			.Where(userProfile => !dbContext.UserBlocks.Any(userBlock =>
				(userBlock.BlockerId == currentUserId && userBlock.BlockedId == userProfile.UserId) ||
				(userBlock.BlockerId == userProfile.UserId && userBlock.BlockedId == currentUserId)));

	public static IQueryable<UserProfile> GroupChatCandidates(this IQueryable<UserProfile> query,
		CommunityDbContext dbContext, UserId currentUserId, ChatId? chatId = null)
		=> query.VisibleTo(dbContext, currentUserId)
			.Where(userProfile => chatId == null || !dbContext.ChatParticipants.Any(chatParticipant =>
				chatParticipant.ChatId == chatId
				&& chatParticipant.UserId == userProfile.UserId
				&& chatParticipant.DeactivatedAt == null))
			.Where(userProfile =>
				!dbContext.UserSettings.Any(userSettings => userSettings.UserId == userProfile.UserId)
				|| dbContext.UserSettings.Any(userSettings =>
					userSettings.UserId == userProfile.UserId &&
					(
						userSettings.GroupInvitePolicy == GroupInvitePolicy.Everyone
						||
						(
							userSettings.GroupInvitePolicy == GroupInvitePolicy.FriendsOnly
							&& dbContext.Friendships.Any(friendship =>
								(friendship.LowerUserId == currentUserId && friendship.HigherUserId == userSettings.UserId) ||
								(friendship.LowerUserId == userSettings.UserId && friendship.HigherUserId == currentUserId))
						)
					)));

	public static IQueryable<UserProfile> Search(this IQueryable<UserProfile> query, string? searchPhrase)
	{
		if (string.IsNullOrWhiteSpace(searchPhrase)) return query;

		return query.Where(profile => EF.Functions.ContainsIgnoreCase(profile.Name, searchPhrase));
	}
}
