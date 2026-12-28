using Payments.Stripe.Contracts.Checkout;

namespace Payments.Stripe.Contracts;

public interface IPaymentsProvider
{
	public Task<CheckoutSession?> CreateCheckoutSession(CheckoutRequest request, CancellationToken cancellationToken);

	public Task<PaymentDetails?> GetPayment(string paymentId, CancellationToken cancellationToken);
}