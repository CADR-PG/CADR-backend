using Shared.Endpoints;

namespace Payments.Stripe.Features;

internal static class EndpointGroups
{
	public static readonly EndpointGroup Payments = new("payments-stripe", "Payments-Stripe");
}
