using Microsoft.EntityFrameworkCore;
using Shared.ValueObjects;
using Shop.Database;
using Shop.Entities.Funds;
using Shop.Entities.Payments;
using Shop.Entities.Users;

namespace Shop.Services;

public sealed class ShopUserService(ShopDbContext dbContext)
{
	public async Task<ShopUser> GetOrCreateShopUser(UserId userId, CancellationToken cancellationToken)
	{
		var shopUser = await dbContext.ShopUsers.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
		if (shopUser is null)
		{
			shopUser = new ShopUser { Id = userId };
			await dbContext.ShopUsers.AddAsync(shopUser, cancellationToken);
		}

		var hasWallet = await dbContext.Wallets.AnyAsync(w => w.UserId == userId, cancellationToken);
		if (!hasWallet)
			await dbContext.Wallets.AddAsync(Wallets.Create(userId), cancellationToken);

		return shopUser;
	}
}