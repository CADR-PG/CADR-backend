using Microsoft.EntityFrameworkCore;
using Shared.ValueObjects;
using Users.Contracts;
using Users.Contracts.ReadModels;
using Users.Database;
using Users.Database.Extensions;
using Users.ReadModels;

namespace Users.Services;

internal sealed class UsersProvider(UsersDbContext dbContext) : IUsersProvider
{
	public async Task<UserReadModel?> GetUser(UserId userId, CancellationToken cancellationToken)
	{
		var user = await dbContext.Users
			.AsNoTracking()
			.ById(userId)
			.FirstOrDefaultAsync(cancellationToken);

		return user?.ToReadModel();
	}

	public async Task<IReadOnlyList<UserId>> GetUserIds(UserId? after, int limit, CancellationToken cancellationToken)
	{
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);

		var query = dbContext.Users.AsNoTracking();

		if (after is { } afterId)
			query = query.After(afterId);

		// Index-only scan of the primary key.
		return await query
			.OrderById()
			.Take(limit)
			.Select(user => user.Id)
			.ToListAsync(cancellationToken);
	}

	public async Task<IReadOnlyList<UserReadModel>> GetUsers(IReadOnlyCollection<UserId> userIds, CancellationToken cancellationToken)
	{
		if (userIds.Count == 0) return [];

		// Projection - reads only the needed columns.
		return await dbContext.Users
			.AsNoTracking()
			.ByIds(userIds)
			.Select(user => new UserReadModel(user.Id, user.Email, user.EmailConfirmation.IsConfirmed, user.LastLoggedInAt))
			.ToListAsync(cancellationToken);
	}

	public async Task<string?> GetLastLoginCountry(UserId userId, CancellationToken cancellationToken)
		=> await dbContext.UserLocationLogs
			.AsNoTracking()
			.ForUser(userId)
			.WithoutFallbackIpAddress()
			.OrderByNewest()
			.Select(log => log.Country)
			.FirstOrDefaultAsync(cancellationToken);
}