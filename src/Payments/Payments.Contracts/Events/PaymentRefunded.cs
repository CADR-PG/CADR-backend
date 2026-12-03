using Wolverine.Attributes;

namespace Payments.Contracts.Events;

[MessageIdentity("payments.payment-refunded")]
public sealed record PaymentRefunded(
	Guid RefundRequestId,
	string CheckoutSessionId,
	long Amount,
	string Currency,
	string Status,
	IReadOnlyDictionary<string, string> Metadata)
{
	public const string TopicName = "payments.payment-refunded";
}