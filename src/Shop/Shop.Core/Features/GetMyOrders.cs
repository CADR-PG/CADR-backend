using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Shop.Core.Database;
using Shop.Core.Entities.Funds;
using Shop.Core.Services;

namespace Shop.Core.Features;

internal readonly record struct GetMyOrders(
	CurrentUser CurrentUser,
	[FromServices] ShopDbContext DbContext)
{
	internal record Item(
		Guid OrderId,
		Guid? GameId,
		string? GameTitle,
		bool IsWalletTopUp,
		bool PaidWithStripe,
		decimal Amount,
		string? Currency,
		string Status,
		bool CanRefund,
		DateTime CreatedAt);
}

internal sealed class GetMyOrdersEndpoint : IGetEndpoint
{
	private const int Limit = 50;

	public static EndpointGroup Group => EndpointGroups.Shop;
	public static string Route => "orders";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.Produces<IReadOnlyList<GetMyOrders.Item>>()
		.RequireAuthorization()
		.ProducesError(401, "`UnauthorizedError`");

	public static async Task<IResult> Handle([AsParameters] GetMyOrders request, CancellationToken cancellationToken)
	{
		var orders = await request.DbContext.Orders
			.Where(order => order.UserId == request.CurrentUser.Id)
			.OrderByDescending(order => order.CreatedAt)
			.Take(Limit)
			.Select(order => new
			{
				order.Id,
				order.GameId,
				GameTitle = request.DbContext.Games.Where(game => game.Id == order.GameId).Select(game => game.Title).FirstOrDefault(),
				order.CheckoutSessionId,
				order.Amount,
				order.Currency,
				order.Status,
				order.CreatedAt,
			})
			.ToListAsync(cancellationToken);

		var items = orders.Select(order => new GetMyOrders.Item(
			order.Id,
			order.GameId,
			order.GameTitle,
			IsWalletTopUp: order.GameId is null,
			PaidWithStripe: order.CheckoutSessionId is not null,
			order.Amount / Price.MinorUnitsPerUnit,
			order.Currency,
			order.Status.ToString(),
			CanRefund: order.Status == OrderStatus.Succeeded && order.CheckoutSessionId is not null,
			order.CreatedAt)).ToList();

		return Results.Ok(items);
	}
}