using Microsoft.Extensions.Options;
using Payments.Stripe.Contracts;
using Payments.Stripe.Contracts.Checkout;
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

	public async Task<PaymentDetails?> GetPayment(string paymentId, CancellationToken cancellationToken)
	{
		Session session;
		try
		{
			session = await new SessionService(stripeClient).GetAsync(
				paymentId,
				new SessionGetOptions { Expand = ["payment_intent.latest_charge"] },
				cancellationToken: cancellationToken);
		}
		catch (StripeException exception) when (exception.StripeError?.Code == "resource_missing")
		{
			return null;
		}

		return new PaymentDetails(
			session.Id,
			ToPaymentStatus(session),
			session.AmountTotal ?? 0,
			session.Currency?.ToUpperInvariant() ?? string.Empty,
			session.Metadata ?? new Dictionary<string, string>());
	}

	private static PaymentStatus ToPaymentStatus(Session session) => (session.Status, session.PaymentStatus) switch
	{
		("expired", _) => PaymentStatus.Expired,
		_ when session.PaymentIntent?.LatestCharge?.Refunded == true => PaymentStatus.Refunded,
		(_, "paid" or "no_payment_required") => PaymentStatus.Succeeded,
		("complete", "unpaid") when session.PaymentIntent?.Status is "canceled" or "requires_payment_method" => PaymentStatus.Failed,
		_ => PaymentStatus.Pending,
	};
}