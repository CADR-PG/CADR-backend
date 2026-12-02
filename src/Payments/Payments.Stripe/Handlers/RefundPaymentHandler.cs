using Payments.Contracts.Commands;
using Payments.Contracts.Events;
using Stripe;
using Stripe.Checkout;
using Wolverine;

namespace Payments.Stripe.Handlers;

public static class RefundPaymentHandler
{
	public static async Task Handle(
		RefundPayment command,
		IStripeClient stripeClient,
		IMessageContext messageContext,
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
		var refund = await new RefundService(stripeClient).CreateAsync(options, requestOptions, cancellationToken);

		await messageContext.PublishAsync(new PaymentRefunded(
			command.RefundRequestId,
			session.Id,
			refund.Amount,
			refund.Currency,
			refund.Status,
			session.Metadata ?? new Dictionary<string, string>()));
	}
}