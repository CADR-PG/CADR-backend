using Shared.ValueObjects;
using Wolverine.Attributes;

namespace Payments.Contracts.Events;

[MessageIdentity("payments.payment-succeeded")]
public sealed record PaymentSucceeded(
	string CheckoutSessionId,
	UserId UserId,
	long Amount,
	string Currency,
	IReadOnlyDictionary<string, string> Metadata)
{
	public const string TopicName = "payments.payment-succeeded";
}