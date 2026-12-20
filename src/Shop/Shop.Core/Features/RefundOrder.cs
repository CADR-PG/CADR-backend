using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Payments.Contracts.Commands;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Shop.Core.Database;
using Shop.Core.Services;
using Wolverine;

namespace Shop.Core.Features;

internal readonly record struct RefundOrder(
	CurrentUser CurrentUser,
	[FromRoute] Guid OrderId,
	[FromServices] ShopDbContext DbContext,
	[FromServices] WalletService WalletService,
	[FromServices] IMessageBus MessageBus)
{
	internal record Result(Guid OrderId, OrderStatus Status);
}

internal sealed class RefundOrderEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Shop;
	public static string Route => "orders/{OrderId}/refund";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.WithDescription(
			"**Optional endpoint.** Requests a full refund of an order paid through Stripe Checkout. " +
			"The same refund can be issued from the Stripe Dashboard instead - both paths end in the same place: " +
			"Stripe sends a webhook, the payment status is read from Stripe and `PaymentStatusChangedHandler` " +
			"marks the order as `Refunded`, removes the game from the library or takes the top-up back from the wallet. " +
			"The request is asynchronous (202 Accepted) - the order status changes once Stripe confirms the refund. " +
			"Orders paid from the wallet cannot be refunded this way.")
		.Produces<RefundOrder.Result>(StatusCodes.Status202Accepted)
		.RequireAuthorization()
		.ProducesError(400, "`OrderNotRefundable`, `WalletFundsAlreadySpent`")
		.ProducesError(401, "`UnauthorizedError`")
		.ProducesError(404, "`OrderNotFound`");

	public static async Task<IResult> Handle([AsParameters] RefundOrder request, CancellationToken cancellationToken)
	{
		var order = await request.DbContext.Orders
			.FirstOrDefaultAsync(order => order.Id == request.OrderId && order.UserId == request.CurrentUser.Id, cancellationToken);

		if (order is null)
			return new ErrorResult("OrderNotFound", "Order does not exist.", 404);

		if (order.Status != OrderStatus.Succeeded || order.CheckoutSessionId is null)
			return new ErrorResult("OrderNotRefundable", "Only completed orders paid through Stripe can be refunded.", 400);

		if (order.IsWalletTopUp && !await request.WalletService.HasFunds(order.UserId, order.Amount, cancellationToken))
			return new ErrorResult("WalletFundsAlreadySpent", "The topped-up funds have already been spent, so the top-up cannot be refunded.", 400);

		await request.MessageBus.SendAsync(new RefundPayment(order.Id, order.CheckoutSessionId, Amount: null));

		return Results.Accepted(value: new RefundOrder.Result(order.Id, order.Status));
	}
}