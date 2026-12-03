using Payments.Contracts.Events;
using Payments.Stripe.Messages;
using Payments.Stripe.Services;
using Stripe;
using Stripe.Checkout;
using Wolverine;

namespace Payments.Stripe.Handlers;

public static class StripeEventReceivedHandler
{
	public static async Task Handle(
		StripeEventReceived message,
		StripeCustomersService customersService,
		IMessageContext messageContext,
		CancellationToken cancellationToken)
	{
		var stripeEvent = EventUtility.ParseEvent(message.Json, throwOnApiVersionMismatch: false);

		if (stripeEvent.Data.Object is not Session session) return;

		var isPaid = stripeEvent.Type switch
		{
			EventTypes.CheckoutSessionCompleted => session.PaymentStatus is "paid" or "no_payment_required" ? true : (bool?)null,
			EventTypes.CheckoutSessionAsyncPaymentSucceeded => true,
			EventTypes.CheckoutSessionAsyncPaymentFailed or EventTypes.CheckoutSessionExpired => false,
			_ => null,
		};

		if (isPaid is null) return;

		var userId = await customersService.FindUser(session.CustomerId, cancellationToken);
		if (userId is null) return;

		var metadata = session.Metadata ?? new Dictionary<string, string>();

		object integrationEvent = isPaid.Value
			? new PaymentSucceeded(session.Id, userId.Value, session.AmountTotal ?? 0, session.Currency, metadata)
			: new PaymentFailed(session.Id, userId.Value, stripeEvent.Type, metadata);

		await messageContext.PublishAsync(integrationEvent);
	}
}