using Shared.ValueObjects;
using Wolverine.Attributes;

namespace Payments.Contracts.Events;

[MessageIdentity("payments.payment-failed")]
public sealed record PaymentFailed(
	string CheckoutSessionId,
	UserId UserId,
	string Reason,
	IReadOnlyDictionary<string, string> Metadata)
{
	public const string TopicName = "payments.payment-failed";
}