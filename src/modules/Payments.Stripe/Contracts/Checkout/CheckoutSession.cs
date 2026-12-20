namespace Payments.Stripe.Contracts.Checkout;

public sealed record CheckoutSession(string Id, Uri Url);