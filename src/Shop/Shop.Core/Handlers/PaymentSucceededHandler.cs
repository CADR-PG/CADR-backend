using Microsoft.EntityFrameworkCore;
using Payments.Contracts.Events;
using Shop.Core.Database;
using Shop.Core.Services;

namespace Shop.Core.Handlers;

public static class PaymentSucceededHandler
{
	public static async Task Handle(
		PaymentSucceeded integrationEvent,
		ShopDbContext dbContext,
		LibraryService libraryService,
		CancellationToken cancellationToken)
	{
		if (!integrationEvent.Metadata.TryGetValue(PaymentMetadata.OrderId, out var orderIdText)
			|| !Guid.TryParse(orderIdText, out var orderId))
			return;

		var order = await dbContext.Orders.FirstOrDefaultAsync(order => order.Id == orderId, cancellationToken);

		if (order?.GameId is null || order.Status == OrderStatus.Succeeded) return;

		order.Status = OrderStatus.Succeeded;

		var isGameInLibrary = await dbContext.LibraryEntries
			.AnyAsync(entry => entry.UserId == order.UserId && entry.GameId == order.GameId, cancellationToken);

		if (isGameInLibrary)
			await dbContext.SaveChangesAsync(cancellationToken);
		else
			await libraryService.GrantAccessToGame(order.UserId, order.GameId.Value, order.Id, cancellationToken);
	}
}