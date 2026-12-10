using Microsoft.EntityFrameworkCore;
using Shared.ValueObjects;
using Shop.Core.Database;
using Users.Contracts;

namespace Shop.Core.Services;

/// <summary>
/// Decides the currency of a user's wallet (stored as <see cref="Entities.Users.ShopUser.PrefferedCurrency"/>).
/// Until the wallet has any history it follows the country of the user's last login
/// (shop users are created at registration, before the first login is known); after that it is locked.
/// </summary>
public sealed class WalletCurrencyService(ShopDbContext dbContext, ShopUserService shopUserService, IUsersProvider usersProvider)
{
	/// <summary>Returns the wallet currency. Changes are tracked, not saved - the caller decides whether to save them.</summary>
	public async Task<string> Resolve(UserId userId, CancellationToken cancellationToken)
	{
		var shopUser = await shopUserService.GetOrCreateShopUser(userId, cancellationToken);

		var hasHistory = await dbContext.WalletTransactions.AnyAsync(transaction => transaction.UserId == userId, cancellationToken);
		if (hasHistory)
			return shopUser.PrefferedCurrency;

		var country = await usersProvider.GetLastLoginCountry(userId, cancellationToken);
		shopUser.PrefferedCurrency = WalletCurrencies.FromCountry(country);

		return shopUser.PrefferedCurrency;
	}
}