using Shared.ValueObjects;

namespace Payments.Stripe.Contracts.Checkout;

public sealed record CheckoutRequest(
	UserId UserId,
	string ProductId,
	string ProductName,
	long Amount,
	string Currency,
	IReadOnlyDictionary<string, string> Metadata);