using Wolverine.Attributes;

namespace Payments.Stripe.Messages;

[MessageIdentity("payments-stripe.stripe-event-received")]
public sealed record StripeEventReceived(string EventId, string EventType, string Json)
{
	public const string QueueName = "payments-stripe.stripe-events";
}