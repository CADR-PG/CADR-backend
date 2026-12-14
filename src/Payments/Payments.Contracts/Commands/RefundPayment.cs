using Wolverine.Attributes;

namespace Payments.Contracts.Commands;

[MessageIdentity("payments.refund-payment")]
public sealed record RefundPayment(Guid RefundRequestId, string CheckoutSessionId, long? Amount);