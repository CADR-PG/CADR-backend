using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Payments.Contracts;
using Payments.Contracts.Checkout;
using Payments.Contracts.Events;
using Shop.Core.Database;
using Shop.Core.Entities.Shopping.Order;
using Shop.Core.Services;

namespace Shop.Core.Handlers;

public static partial class PaymentStatusChangedHandler
{
	public static async Task Handle(
		PaymentStatusChanged message,
		IPaymentsProvider paymentsProvider,
		ShopDbContext dbContext,
		LibraryService libraryService,
		WalletService walletService,
		ILogger<PaymentStatusChanged> logger,
		CancellationToken cancellationToken)
	{
		var payment = await paymentsProvider.GetPayment(message.PaymentId, cancellationToken);
		if (payment is null)
		{
			LogPaymentNotFound(logger, message.PaymentId);
			return;
		}

		if (!payment.Metadata.TryGetValue(PaymentMetadata.OrderId, out var orderIdText)
			|| !Guid.TryParse(orderIdText, out var orderId))
		{
			LogNotAShopPayment(logger, payment.PaymentId);
			return;
		}

		var order = await dbContext.Orders.FirstOrDefaultAsync(order => order.Id == orderId, cancellationToken);
		if (order is null)
		{
			LogOrderNotFound(logger, orderId, payment.PaymentId);
			return;
		}

		var previousStatus = order.Status;

		await using var transaction = dbContext.Database.CurrentTransaction is null
			? await dbContext.Database.BeginTransactionAsync(cancellationToken)
			: null;

		switch (payment.Status)
		{
			case PaymentStatus.Succeeded:
				await OnSucceeded(order, dbContext, libraryService, walletService, logger, cancellationToken);
				break;
			case PaymentStatus.Failed:
				OnFailed(order, OrderStatus.Failed);
				break;
			case PaymentStatus.Expired:
				OnFailed(order, OrderStatus.Expired);
				break;
			case PaymentStatus.Refunded:
				await OnRefunded(order, dbContext, walletService, logger, cancellationToken);
				break;
			case PaymentStatus.Pending:
				break;
		}

		await dbContext.SaveChangesAsync(cancellationToken);

		if (transaction is not null)
			await transaction.CommitAsync(cancellationToken);

		if (order.Status == previousStatus)
			LogStatusUnchanged(logger, order.Id, payment.PaymentId, payment.Status, order.Status);
		else
			LogStatusChanged(logger, order.Id, payment.PaymentId, payment.Status, previousStatus, order.Status);
	}

	private static async Task OnSucceeded(
		Order order,
		ShopDbContext dbContext,
		LibraryService libraryService,
		WalletService walletService,
		ILogger logger,
		CancellationToken cancellationToken)
	{
		if (order.Status == OrderStatus.Succeeded) return;

		order.Status = OrderStatus.Succeeded;

		if (order.IsWalletTopUp)
		{
			await walletService.Credit(order.UserId, order.Amount, order.Currency ?? WalletCurrencies.Default, order.Id, cancellationToken);
			LogWalletToppedUp(logger, order.UserId.Value, order.Amount, order.Currency, order.Id);
			return;
		}

		var isGameInLibrary = await dbContext.LibraryEntries
			.AnyAsync(entry => entry.UserId == order.UserId && entry.GameId == order.GameId, cancellationToken);

		if (!isGameInLibrary)
			await libraryService.GrantAccessToGame(order.UserId, order.GameId!.Value, order.Id, cancellationToken);
	}

	private static async Task OnRefunded(
		Order order,
		ShopDbContext dbContext,
		WalletService walletService,
		ILogger logger,
		CancellationToken cancellationToken)
	{
		if (order.Status != OrderStatus.Succeeded) return;

		order.Status = OrderStatus.Refunded;

		if (!order.IsWalletTopUp)
		{
			await dbContext.LibraryEntries
				.Where(entry => entry.OrderId == order.Id)
				.ExecuteDeleteAsync(cancellationToken);
			return;
		}

		var currency = order.Currency ?? WalletCurrencies.Default;
		if (!await walletService.TryRefundTopUp(order.UserId, order.Amount, currency, order.Id, cancellationToken))
			LogTopUpRefundNotCovered(logger, order.Id, order.UserId.Value, order.Amount, currency);
	}

	private static void OnFailed(Order order, OrderStatus newStatus)
	{
		if (order.Status != OrderStatus.Created) return;

		order.Status = newStatus;
	}

	[LoggerMessage(LogLevel.Information, "Order {OrderId}: {PreviousStatus} -> {NewStatus} (payment {PaymentId} is {PaymentStatus})")]
	private static partial void LogStatusChanged(ILogger logger, Guid orderId, string paymentId, PaymentStatus paymentStatus, OrderStatus previousStatus, OrderStatus newStatus);

	[LoggerMessage(LogLevel.Information, "Order {OrderId} stays {Status} (payment {PaymentId} is {PaymentStatus})")]
	private static partial void LogStatusUnchanged(ILogger logger, Guid orderId, string paymentId, PaymentStatus paymentStatus, OrderStatus status);

	[LoggerMessage(LogLevel.Information, "Wallet of user {UserId} topped up by {Amount} {Currency} (order {OrderId})")]
	private static partial void LogWalletToppedUp(ILogger logger, Guid userId, long amount, string? currency, Guid orderId);

	[LoggerMessage(LogLevel.Error, "Top-up {OrderId} was refunded, but the wallet of user {UserId} no longer has {Amount} {Currency} - balance left unchanged")]
	private static partial void LogTopUpRefundNotCovered(ILogger logger, Guid orderId, Guid userId, long amount, string currency);

	[LoggerMessage(LogLevel.Warning, "Payment {PaymentId} not found in the payment provider")]
	private static partial void LogPaymentNotFound(ILogger logger, string paymentId);

	[LoggerMessage(LogLevel.Debug, "Payment {PaymentId} has no shop order id - not a shop payment")]
	private static partial void LogNotAShopPayment(ILogger logger, string paymentId);

	[LoggerMessage(LogLevel.Warning, "Order {OrderId} of payment {PaymentId} not found")]
	private static partial void LogOrderNotFound(ILogger logger, Guid orderId, string paymentId);
}
