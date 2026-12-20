using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using Shop.Database;
using Shop.Services;
using Users.Contracts;

namespace Shop.Functions;

public sealed class SynchronizeShopUsersFunction(ShopDbContext dbContext, IUsersProvider usersProvider, ILoggerFactory loggerFactory)
{
	public const string Name = "Shop-SynchronizeShopUsers";

	public const string Schedule = "0 0 0 * * *";

	[Function(Name)]
	public Task Run([TimerTrigger(Schedule)] TimerInfo timer, CancellationToken cancellationToken)
		=> new ShopUsersSynchronizer(dbContext, usersProvider, loggerFactory.CreateLogger<ShopUsersSynchronizer>())
			.SynchronizeAll(cancellationToken);
}