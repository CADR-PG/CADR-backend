using Payments.Contracts;
using Payments.Contracts.Checkout;
using Stripe;
using Stripe.Checkout;

namespace Payments.Stripe.Services;

internal sealed class PaymentsProvider(
	StripeCustomersService customersService,
	StripeProductsService productsService,
	IStripeClient stripeClient
) : IPaymentsProvider
{
	private const string SuccessUrl = "https://localhost:5173/?session_id={CHECKOUT_SESSION_ID}";
	private const string CancelUrl = "https://localhost:5173/";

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
			SuccessUrl = SuccessUrl,
			CancelUrl = CancelUrl,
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