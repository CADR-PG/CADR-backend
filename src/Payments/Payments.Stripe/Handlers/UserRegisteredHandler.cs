using Payments.Stripe.Services;
using Users.Contracts.Events;

namespace Payments.Stripe.Handlers;

public static class UserRegisteredHandler
{
	public static Task Handle(UserRegistered integrationEvent, StripeCustomersService customersService, CancellationToken cancellationToken)
		=> customersService.GetOrCreate(integrationEvent.UserId, cancellationToken);
}