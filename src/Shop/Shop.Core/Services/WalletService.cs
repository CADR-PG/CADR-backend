using Microsoft.EntityFrameworkCore;
using Shared.Exceptions;
using Shared.ValueObjects;
using Shop.Core.Database;
using Shop.Core.Entities.Payments;

namespace Shop.Core.Services;

public sealed class WalletService(ShopDbContext dbContext, ShopUserService shopUserService)
{
	public Task<bool> TryCharge(UserId userId, long amount, string currency, Guid orderId, CancellationToken cancellationToken)
		=> TryDebit(userId, amount, currency, orderId, Transactions.Purchase, cancellationToken);

	public Task<bool> TryRefundTopUp(UserId userId, long amount, string currency, Guid orderId, CancellationToken cancellationToken)
		=> TryDebit(userId, amount, currency, orderId, Transactions.Refund, cancellationToken);

	public async Task<bool> HasFunds(UserId userId, long amount, CancellationToken cancellationToken)
		=> await dbContext.Wallets.AnyAsync(wallet => wallet.UserId == userId && wallet.Ballance >= amount, cancellationToken);

	private async Task<bool> TryDebit(
		UserId userId,
		long amount,
		string currency,
		Guid orderId,
		Func<Guid, UserId, Guid, long, string, Transactions> createTransaction,
		CancellationToken cancellationToken)
	{
		var wallet = await dbContext.Wallets
			.Where(wallet => wallet.UserId == userId)
			.Join(dbContext.ShopUsers, wallet => wallet.UserId, user => user.Id,
				(wallet, user) => new { wallet.Id, user.PrefferedCurrency })
			.FirstOrDefaultAsync(cancellationToken);
		if (wallet is null || !WalletCurrencies.AreSame(wallet.PrefferedCurrency, currency)) return false;

		var updated = await dbContext.Wallets
			.Where(w => w.Id == wallet.Id && w.Ballance >= amount)
			.ExecuteUpdateAsync(set => set.SetProperty(w => w.Ballance, w => w.Ballance - amount), cancellationToken);
		if (updated == 0) return false;

		await dbContext.WalletTransactions.AddAsync(createTransaction(wallet.Id, userId, orderId, amount, currency), cancellationToken);
		return true;
	}

	public async Task Credit(UserId userId, long amount, string currency, Guid orderId, CancellationToken cancellationToken)
	{
		var shopUser = await shopUserService.GetOrCreateShopUser(userId, cancellationToken);

		var hasHistory = await dbContext.WalletTransactions.AnyAsync(transaction => transaction.UserId == userId, cancellationToken);
		if (!hasHistory)
			shopUser.PrefferedCurrency = currency.ToUpperInvariant();
		else if (!WalletCurrencies.AreSame(shopUser.PrefferedCurrency, currency))
			throw new CadrException($"Cannot credit {currency} to a wallet kept in {shopUser.PrefferedCurrency} (order {orderId}).");

		await dbContext.SaveChangesAsync(cancellationToken);

		var walletId = await dbContext.Wallets
			.Where(wallet => wallet.UserId == userId)
			.Select(wallet => wallet.Id)
			.FirstAsync(cancellationToken);

		await dbContext.Wallets
			.Where(wallet => wallet.Id == walletId)
			.ExecuteUpdateAsync(set => set.SetProperty(wallet => wallet.Ballance, wallet => wallet.Ballance + amount), cancellationToken);

		await dbContext.WalletTransactions.AddAsync(Transactions.TopUp(walletId, userId, orderId, amount, currency), cancellationToken);
	}
}