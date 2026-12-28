using Payments.Stripe.Contracts.Commands;
using Stripe;
using Stripe.Checkout;

namespace Payments.Stripe.Handlers;

public static class RefundPaymentHandler
{
	public static async Task Handle(
		RefundPayment command,
		IStripeClient stripeClient,
		CancellationToken cancellationToken)
	{
		var session = await new SessionService(stripeClient).GetAsync(command.CheckoutSessionId, cancellationToken: cancellationToken);

		if (session.PaymentIntentId is null) return;

		var options = new RefundCreateOptions
		{
			PaymentIntent = session.PaymentIntentId,
			Amount = command.Amount,
			Metadata = new Dictionary<string, string> { ["refundRequestId"] = command.RefundRequestId.ToString() },
		};
		var requestOptions = new RequestOptions { IdempotencyKey = $"refund-{command.RefundRequestId}" };
		await new RefundService(stripeClient).CreateAsync(options, requestOptions, cancellationToken);
	}
}