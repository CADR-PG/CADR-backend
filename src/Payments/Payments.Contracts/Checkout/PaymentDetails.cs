namespace Payments.Contracts.Checkout;

public enum PaymentStatus
{
	Pending,
	Succeeded,
	Failed,
	Expired,
	Refunded,
}

public sealed record PaymentDetails(
	string PaymentId,
	PaymentStatus Status,
	long Amount,
	string Currency,
	IReadOnlyDictionary<string, string> Metadata);
