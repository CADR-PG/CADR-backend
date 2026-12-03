using Microsoft.EntityFrameworkCore;
using Payments.Contracts.Events;
using Shop.Core.Database;
using Shop.Core.Services;

namespace Shop.Core.Handlers;

public static class PaymentFailedHandler
{
	private const string CheckoutSessionExpired = "checkout.session.expired";

	public static async Task Handle(
		PaymentFailed integrationEvent,
		ShopDbContext dbContext,
		CancellationToken cancellationToken)
	{
		if (!integrationEvent.Metadata.TryGetValue(PaymentMetadata.OrderId, out var orderIdText)
			|| !Guid.TryParse(orderIdText, out var orderId))
			return;

		var order = await dbContext.Orders.FirstOrDefaultAsync(order => order.Id == orderId, cancellationToken);

		if (order is null || order.Status != OrderStatus.Created) return;

		order.Status = integrationEvent.Reason == CheckoutSessionExpired ? OrderStatus.Expired : OrderStatus.Failed;
	}
}