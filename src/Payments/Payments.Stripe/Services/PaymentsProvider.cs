using Microsoft.Extensions.Options;
using Payments.Contracts;
using Payments.Contracts.Checkout;
using Payments.Stripe.Settings;
using Stripe;
using Stripe.Checkout;

namespace Payments.Stripe.Services;

internal sealed class PaymentsProvider(
	StripeCustomersService customersService,
	StripeProductsService productsService,
	IStripeClient stripeClient,
	IOptions<StripeClientSettings> settings
) : IPaymentsProvider
{
	public async Task<CheckoutSession?> CreateCheckoutSession(CheckoutRequest request, CancellationToken cancellationToken)
	{
		var customerId = await customersService.GetOrCreate(request.UserId, cancellationToken);
		if (customerId is null) return null;

		await productsService.Ensure(request.ProductId, request.ProductName, cancellationToken);

		var metadata = new Dictionary<string, string>(request.Metadata) { ["userId"] = request.UserId.Value.ToString() };

		var options = new SessionCreateOptions
		{
			Mode = "payment",
			Customer = customerId,
			// OriginalString keeps the {CHECKOUT_SESSION_ID} placeholder exactly as configured
			SuccessUrl = settings.Value.SuccessUrl.OriginalString,
			CancelUrl = settings.Value.CancelUrl.OriginalString,
			LineItems =
			[
				new SessionLineItemOptions
				{
					PriceData = new SessionLineItemPriceDataOptions
					{
						Product = request.ProductId,
						Currency = request.Currency.ToLowerInvariant(),
						UnitAmount = request.Amount,
					},
					Quantity = 1,
				},
			],
			Metadata = metadata,
			PaymentIntentData = new SessionPaymentIntentDataOptions { Metadata = metadata },
		};

		var session = await new SessionService(stripeClient).CreateAsync(options, cancellationToken: cancellationToken);

		return new CheckoutSession(session.Id, new Uri(session.Url));
	}
}