using Community.Entities.Friendships;
using Microsoft.EntityFrameworkCore;
using Shared.Database;
using Shared.ValueObjects;

namespace Community.Database.Extensions;

internal static class FriendshipsQueries
{
	public static IQueryable<Friendship> ForUser(this IQueryable<Friendship> query, UserId userId)
		=> query.Where(friendship => friendship.LowerUserId == userId || friendship.HigherUserId == userId);

	public static IQueryable<Friendship> Between(this IQueryable<Friendship> query, UserId lowerUserId, UserId higherUserId)
		=> query.Where(friendship => friendship.LowerUserId == lowerUserId && friendship.HigherUserId == higherUserId);

	public static IQueryable<Friendship> Search(this IQueryable<Friendship> query, string? searchPhrase, UserId currentUserId)
	{
		if (string.IsNullOrWhiteSpace(searchPhrase)) return query;

		return query.Where(friendship => friendship.LowerUserId == currentUserId
			? EF.Functions.ContainsIgnoreCase(friendship.HigherUser!.Name, searchPhrase)
			: EF.Functions.ContainsIgnoreCase(friendship.LowerUser!.Name, searchPhrase));
	}
}
