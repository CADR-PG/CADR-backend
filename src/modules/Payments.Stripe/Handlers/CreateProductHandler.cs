using Payments.Stripe.Contracts.Commands;
using Payments.Stripe.Services;

namespace Payments.Stripe.Handlers;

public static class CreateProductHandler
{
	public static Task Handle(CreateProduct command, StripeProductsService productsService, CancellationToken cancellationToken)
		=> productsService.Ensure(command, cancellationToken);
}