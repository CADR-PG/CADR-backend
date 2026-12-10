using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Shared.ValueObjects;
using Shop.Core.Database;
using Shop.Core.Database.Extensions;
using Shop.Core.Entities.Funds;
using Shop.Core.Entities.Payments;
using Shop.Core.Entities.Users;
using Users.Contracts;

namespace Shop.Core.Services;

internal sealed partial class ShopUsersSynchronizer(
	ShopDbContext dbContext,
	IUsersProvider usersProvider,
	ILogger<ShopUsersSynchronizer> logger)
{
	internal const int BatchSize = 1000;
	private const int MaxAttemptsPerBatch = 3;

	public async Task<int> SynchronizeAll(CancellationToken cancellationToken)
	{
		var synchronizedUsers = 0;
		UserId? after = null;

		while (true)
		{
			var userIds = await usersProvider.GetUserIds(after, BatchSize, cancellationToken);
			if (userIds.Count == 0) break;

			synchronizedUsers += await SynchronizeBatch(userIds, cancellationToken);

			if (userIds.Count < BatchSize) break;
			after = userIds[^1];
		}

		LogSynchronized(synchronizedUsers);
		return synchronizedUsers;
	}

	private async Task<int> SynchronizeBatch(IReadOnlyList<UserId> userIds, CancellationToken cancellationToken)
	{
		for (var attempt = 1; ; attempt++)
		{
			var (missingShopUserIds, missingWalletIds) = await FindMissing(userIds, cancellationToken);
			if (missingShopUserIds.Count == 0 && missingWalletIds.Count == 0) return 0;

			foreach (var userId in missingShopUserIds)
			{
				dbContext.ShopUsers.Add(new ShopUser { Id = userId });
				dbContext.Wallets.Add(Wallets.Create(userId));
			}

			foreach (var userId in missingWalletIds)
				dbContext.Wallets.Add(Wallets.Create(userId));

			try
			{
				await dbContext.SaveChangesAsync(cancellationToken);
				return missingShopUserIds.Count + missingWalletIds.Count;
			}
			catch (DbUpdateException exception) when (exception.IsUniqueViolation() && attempt < MaxAttemptsPerBatch)
			{
				LogBatchConflict(attempt);
			}
			finally
			{
				dbContext.ChangeTracker.Clear();
			}
		}
	}

	private async Task<(List<UserId> MissingShopUserIds, List<UserId> MissingWalletIds)> FindMissing(
		IReadOnlyList<UserId> userIds, CancellationToken cancellationToken)
	{
		var existingShopUsers = await dbContext.ShopUsers
			.AsNoTracking()
			.Where(shopUser => userIds.Contains(shopUser.Id))
			.Select(shopUser => new
			{
				shopUser.Id,
				HasWallet = dbContext.Wallets.Any(wallet => wallet.UserId == shopUser.Id)
			})
			.ToDictionaryAsync(shopUser => shopUser.Id, shopUser => shopUser.HasWallet, cancellationToken);

		var missingShopUserIds = userIds.Where(userId => !existingShopUsers.ContainsKey(userId)).ToList();
		var missingWalletIds = existingShopUsers.Where(shopUser => !shopUser.Value).Select(shopUser => shopUser.Key).ToList();

		return (missingShopUserIds, missingWalletIds);
	}

	[LoggerMessage(LogLevel.Information, "Shop users synchronized: created missing data of {Count} users.")]
	private partial void LogSynchronized(int count);

	[LoggerMessage(LogLevel.Warning, "Shop users synchronization batch conflicted with a concurrent insert (attempt {Attempt}), retrying.")]
	private partial void LogBatchConflict(int attempt);
}