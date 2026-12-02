using Shared.ValueObjects;

namespace Payments.Contracts.Checkout;

public sealed record CheckoutRequest(
	UserId UserId,
	string ProductId,
	string ProductName,
	long Amount,
	string Currency,
	IReadOnlyDictionary<string, string> Metadata);