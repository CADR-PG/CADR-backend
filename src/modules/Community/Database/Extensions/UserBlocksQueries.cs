using Community.Entities.UserBlocks;
using Microsoft.EntityFrameworkCore;
using Shared.Database;
using Shared.ValueObjects;

namespace Community.Database.Extensions;

internal static class UserBlocksQueries
{
	public static IQueryable<UserBlock> Between(this IQueryable<UserBlock> query, UserId firstUserId, UserId secondUserId)
	{
		return query.Where(userBlock =>
			(userBlock.BlockerId == firstUserId && userBlock.BlockedId == secondUserId) ||
			(userBlock.BlockerId == secondUserId && userBlock.BlockedId == firstUserId));
	}

	public static IQueryable<UserBlock> BlockedBy(this IQueryable<UserBlock> query, UserId blockerId)
		=> query.Where(block => block.BlockerId == blockerId);

	public static IQueryable<UserBlock> ByBlockedUserId(this IQueryable<UserBlock> query, UserId blockedId)
		=> query.Where(block => block.BlockedId == blockedId);

	public static IQueryable<UserBlock> Search(this IQueryable<UserBlock> query, string? searchPhrase)
	{
		if (string.IsNullOrWhiteSpace(searchPhrase)) return query;

		return query.Where(block => EF.Functions.ContainsIgnoreCase(block.BlockedProfile!.Name, searchPhrase));
	}
}
