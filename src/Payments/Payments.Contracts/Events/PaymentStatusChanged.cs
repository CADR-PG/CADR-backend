using Wolverine.Attributes;

namespace Payments.Contracts.Events;

[MessageIdentity("payments.payment-status-changed")]
public sealed record PaymentStatusChanged(string PaymentId)
{
	public const string TopicName = "payments.payment-status-changed";
}
