using Payments.Contracts.Checkout;

namespace Payments.Contracts;

public interface IPaymentsProvider
{
	public Task<CheckoutSession?> CreateCheckoutSession(CheckoutRequest request, CancellationToken cancellationToken);

	public Task<PaymentDetails?> GetPayment(string paymentId, CancellationToken cancellationToken);
}