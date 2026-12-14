using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using Shop.Core.Database;
using Shop.Core.Services;
using Users.Contracts;

namespace Shop.Core.Functions;

public sealed class SynchronizeShopUsersFunction(ShopDbContext dbContext, IUsersProvider usersProvider, ILoggerFactory loggerFactory)
{
	public const string Name = "Shop-SynchronizeShopUsers";

	public const string Schedule = "0 0 0 * * *";

	[Function(Name)]
	public Task Run([TimerTrigger(Schedule)] TimerInfo timer, CancellationToken cancellationToken)
		=> new ShopUsersSynchronizer(dbContext, usersProvider, loggerFactory.CreateLogger<ShopUsersSynchronizer>())
			.SynchronizeAll(cancellationToken);
}