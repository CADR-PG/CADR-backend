using Shop.Core.Services;
using Users.Contracts.Events;

namespace Shop.Core.Handlers;

public static class UserRegisteredHandler
{
	public static Task Handle(UserRegistered integrationEvent, ShopUserService shopUserService, CancellationToken cancellationToken)
		=> shopUserService.GetOrCreateShopUser(integrationEvent.UserId, cancellationToken);
}