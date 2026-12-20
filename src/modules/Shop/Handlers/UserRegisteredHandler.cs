using Shop.Services;
using Users.Contracts.Events;

namespace Shop.Handlers;

public static class UserRegisteredHandler
{
	public static Task Handle(UserRegistered integrationEvent, ShopUserService shopUserService, CancellationToken cancellationToken)
		=> shopUserService.GetOrCreateShopUser(integrationEvent.UserId, cancellationToken);
}