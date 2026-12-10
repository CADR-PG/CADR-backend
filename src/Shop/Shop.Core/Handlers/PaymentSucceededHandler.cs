using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Payments.Contracts.Events;
using Shop.Core.Database;
using Shop.Core.Entities.Shopping.Order;
using Shop.Core.Services;

namespace Shop.Core.Handlers;

public static partial class PaymentSucceededHandler
{
	[LoggerMessage(LogLevel.Information, "Wallet of user {UserId} topped up by {Amount} {Currency} (order {OrderId})")]
	private static partial void LogWalletToppedUp(ILogger logger, Guid userId, long amount, string? currency, Guid orderId);

	public static async Task Handle(
		PaymentSucceeded integrationEvent,
		ShopDbContext dbContext,
		LibraryService libraryService,
		WalletService walletService,
		ILogger<PaymentSucceeded> logger,
		CancellationToken cancellationToken)
	{
		if (!integrationEvent.Metadata.TryGetValue(PaymentMetadata.OrderId, out var orderIdText)
			|| !Guid.TryParse(orderIdText, out var orderId))
			return;

		var order = await dbContext.Orders.FirstOrDefaultAsync(order => order.Id == orderId, cancellationToken);

		// Stripe can deliver the same event more than once - a succeeded order is never processed twice
		if (order is null || order.Status == OrderStatus.Succeeded) return;

		order.Status = OrderStatus.Succeeded;

		if (order.IsWalletTopUp)
		{
			await TopUpWallet(order, dbContext, walletService, cancellationToken);
			LogWalletToppedUp(logger, order.UserId.Value, order.Amount, order.Currency, order.Id);
			return;
		}

		var isGameInLibrary = await dbContext.LibraryEntries
			.AnyAsync(entry => entry.UserId == order.UserId && entry.GameId == order.GameId, cancellationToken);

		if (isGameInLibrary)
			await dbContext.SaveChangesAsync(cancellationToken);
		else
			await libraryService.GrantAccessToGame(order.UserId, order.GameId!.Value, order.Id, cancellationToken);
	}

	private static async Task TopUpWallet(Order order, ShopDbContext dbContext, WalletService walletService, CancellationToken cancellationToken)
	{
		// Order status, balance and history entry are saved all-or-nothing. Wolverine may already have
		// opened a transaction for this handler - then the changes simply join it.
		await using var transaction = dbContext.Database.CurrentTransaction is null
			? await dbContext.Database.BeginTransactionAsync(cancellationToken)
			: null;

		// The amount comes from our own order, not from the client
		await walletService.Credit(order.UserId, order.Amount, order.Currency ?? WalletCurrencies.Default, order.Id, cancellationToken);
		await dbContext.SaveChangesAsync(cancellationToken);

		if (transaction is not null)
			await transaction.CommitAsync(cancellationToken);
	}
}