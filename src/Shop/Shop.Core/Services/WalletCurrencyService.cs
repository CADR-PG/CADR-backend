using Microsoft.EntityFrameworkCore;
using Shared.ValueObjects;
using Shop.Core.Database;
using Users.Contracts;

namespace Shop.Core.Services;

public sealed class WalletCurrencyService(ShopDbContext dbContext, ShopUserService shopUserService, IUsersProvider usersProvider)
{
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