using Shared.Endpoints;

namespace Payments.Stripe.Endpoints;

internal static class EndpointGroups
{
	public static readonly EndpointGroup Payments = new("payments-stripe", "Payments-Stripe");
}
