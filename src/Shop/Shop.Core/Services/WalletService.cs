using Microsoft.EntityFrameworkCore;
using Shared.Exceptions;
using Shared.ValueObjects;
using Shop.Core.Database;
using Shop.Core.Entities.Payments;

namespace Shop.Core.Services;

/// <summary>
/// The only place that changes wallet balances. Each change is a single atomic SQL UPDATE
/// (no read-modify-write, so concurrent requests cannot both spend the same money) plus a history entry.
/// Callers must run it inside a database transaction and call SaveChanges, so the balance and history are saved together.
/// </summary>
public sealed class WalletService(ShopDbContext dbContext, ShopUserService shopUserService)
{
	/// <summary>
	/// Takes <paramref name="amount"/> from the wallet. Returns false if the wallet is missing, has too little money,
	/// or is kept in a different currency than <paramref name="currency"/> (no exchange rates - the payment is refused).
	/// </summary>
	public async Task<bool> TryCharge(UserId userId, long amount, string currency, Guid orderId, CancellationToken cancellationToken)
	{
		var wallet = await dbContext.Wallets
			.Where(wallet => wallet.UserId == userId)
			.Join(dbContext.ShopUsers, wallet => wallet.UserId, user => user.Id,
				(wallet, user) => new { wallet.Id, user.PrefferedCurrency })
			.FirstOrDefaultAsync(cancellationToken);
		if (wallet is null || !WalletCurrencies.AreSame(wallet.PrefferedCurrency, currency)) return false;

		// The balance check and the subtraction happen in one statement - the database locks the row,
		// so a second concurrent purchase sees the already reduced balance
		var updated = await dbContext.Wallets
			.Where(w => w.Id == wallet.Id && w.Ballance >= amount)
			.ExecuteUpdateAsync(set => set.SetProperty(w => w.Ballance, w => w.Ballance - amount), cancellationToken);
		if (updated == 0) return false;

		await dbContext.WalletTransactions.AddAsync(Transactions.Purchase(wallet.Id, userId, orderId, amount, currency), cancellationToken);
		return true;
	}

	/// <summary>
	/// Adds <paramref name="amount"/> in <paramref name="currency"/> to the wallet, creating the wallet if the user has none yet.
	/// The first money that enters the wallet locks its currency.
	/// </summary>
	public async Task Credit(UserId userId, long amount, string currency, Guid orderId, CancellationToken cancellationToken)
	{
		var shopUser = await shopUserService.GetOrCreateShopUser(userId, cancellationToken);

		var hasHistory = await dbContext.WalletTransactions.AnyAsync(transaction => transaction.UserId == userId, cancellationToken);
		if (!hasHistory)
			shopUser.PrefferedCurrency = currency.ToUpperInvariant();
		else if (!WalletCurrencies.AreSame(shopUser.PrefferedCurrency, currency))
			// Top-up orders are created in the wallet currency, so this means a bug - fail loudly instead of mixing currencies
			throw new CadrException($"Cannot credit {currency} to a wallet kept in {shopUser.PrefferedCurrency} (order {orderId}).");

		await dbContext.SaveChangesAsync(cancellationToken); // persists a just-created wallet so the UPDATE can find it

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