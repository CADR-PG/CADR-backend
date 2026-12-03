using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Payments.Contracts;
using Payments.Contracts.Checkout;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Shop.Core.Database;
using Shop.Core.Entities.Shopping.Order;
using Shop.Core.Services;

namespace Shop.Core.Features;

internal sealed record BuyGame([FromBody] BuyGame.Data Body, CurrentUser CurrentUser) : IHttpRequest
{
	internal record Data(Guid GameId, PaymentMethods PaymentMethod = PaymentMethods.Stripe);

	internal enum PaymentMethods
	{
		Stripe,

		Wallet,
	}

	internal record Result(Guid OrderId, Uri? CheckoutUrl);
}

internal sealed class BuyGameEndpoint : IEndpoint
{
	public static void Register(IEndpointRouteBuilder endpoints) => endpoints
		.MapPost<BuyGame, BuyGameHandler>("buy-game")
		.RequireAuthorization()
		.Produces<BuyGame.Result>()
		.ProducesError(401, "`UnauthorizedError")
		.ProducesError(404, "`NotFoundError`");
}

internal sealed class BuyGameHandler(
	ShopDbContext dbContext,
	LibraryService libraryService,
	IPaymentsProvider paymentsProvider
	) : IHttpRequestHandler<BuyGame>
{
	public async Task<IResult> Handle(BuyGame request, CancellationToken cancellationToken)
	{
		var gameId = request.Body.GameId;
		var userId = request.CurrentUser.Id;

		var game = await dbContext.Games.Include(g => g.Price).FirstOrDefaultAsync(g => g.Id == gameId, cancellationToken);
		var isGameInLibrary = await dbContext.LibraryEntries.AnyAsync(l => l.GameId == gameId && l.UserId == userId, cancellationToken);
		if (isGameInLibrary)
			return Results.Problem("Game already in library");
		if (game is null)
			return Results.Problem("Game not found");

		var price = game.Price.Amount;

		if (game.Price.IsFree)
		{
			var freeOrder = Order.Create(userId, gameId, price, game.Price.Currency, OrderStatus.Succeeded);
			await dbContext.Orders.AddAsync(freeOrder, cancellationToken);
			await libraryService.GrantAccessToGame(userId, gameId, freeOrder.Id, cancellationToken);
			return Results.Ok(new BuyGame.Result(freeOrder.Id, CheckoutUrl: null));
		}

		if (request.Body.PaymentMethod == BuyGame.PaymentMethods.Wallet)
		{
			var wallet = await dbContext.Wallets.FirstOrDefaultAsync(u => u.UserId == userId, cancellationToken);
			if (wallet is null)
				return Results.Problem("Wallet is not initialized");

			if (wallet.Ballance < price)
				return Results.Problem("You don't have enough funds to buy this game");

			wallet.Ballance -= price;

			var walletOrder = Order.Create(userId, gameId, price, game.Price.Currency, OrderStatus.Succeeded);
			await dbContext.Orders.AddAsync(walletOrder, cancellationToken);
			await libraryService.GrantAccessToGame(userId, gameId, walletOrder.Id, cancellationToken);
			return Results.Ok(new BuyGame.Result(walletOrder.Id, CheckoutUrl: null));
		}

		var order = Order.Create(userId, gameId, price, game.Price.Currency, OrderStatus.Created);

		var session = await paymentsProvider.CreateCheckoutSession(new CheckoutRequest(
			userId,
			ProductId: game.Id.ToString(),
			ProductName: game.Title,
			price,
			game.Price.Currency,
			Metadata: new Dictionary<string, string>
			{
				[PaymentMetadata.OrderId] = order.Id.ToString(),
				[PaymentMetadata.GameId] = game.Id.ToString(),
			}), cancellationToken);
		if (session is null)
			return Results.NotFound();

		order.CheckoutSessionId = session.Id;
		await dbContext.Orders.AddAsync(order, cancellationToken);
		await dbContext.SaveChangesAsync(cancellationToken);

		return Results.Ok(new BuyGame.Result(order.Id, session.Url));
	}
}