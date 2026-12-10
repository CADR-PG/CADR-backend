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
using System.Text.Json.Serialization;

namespace Shop.Core.Features;

internal sealed record BuyGame([FromBody] BuyGame.Data Body, CurrentUser CurrentUser) : IHttpRequest
{
	internal record Data(Guid GameId, PaymentMethods PaymentMethod = PaymentMethods.Stripe);

	// Sent by the frontend as "Stripe" / "Wallet"
	[JsonConverter(typeof(JsonStringEnumConverter<PaymentMethods>))]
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
		.ProducesError(400, "`InsufficientWalletFunds`")
		.ProducesError(401, "`UnauthorizedError")
		.ProducesError(404, "`GameNotFound`, `GameNotAvailableInCurrency`, `NotFoundError`")
		.ProducesError(409, "`GameAlreadyInLibrary`");
}

internal sealed class BuyGameHandler(
	ShopDbContext dbContext,
	LibraryService libraryService,
	WalletService walletService,
	WalletCurrencyService walletCurrencyService,
	IPaymentsProvider paymentsProvider
	) : IHttpRequestHandler<BuyGame>
{
	public async Task<IResult> Handle(BuyGame request, CancellationToken cancellationToken)
	{
		var gameId = request.Body.GameId;
		var userId = request.CurrentUser.Id;

		var game = await dbContext.Games.Include(g => g.Prices).FirstOrDefaultAsync(g => g.Id == gameId, cancellationToken);
		var isGameInLibrary = await dbContext.LibraryEntries.AnyAsync(l => l.GameId == gameId && l.UserId == userId, cancellationToken);
		if (isGameInLibrary)
			return new ErrorResult("GameAlreadyInLibrary", "This game is already in your library.", 409);
		if (game is null)
			return new ErrorResult("GameNotFound", "Game does not exist.", 404);

		// The user pays in their wallet currency - a game without a price in it is not sold to them
		var currency = await walletCurrencyService.Resolve(userId, cancellationToken);
		await dbContext.SaveChangesAsync(cancellationToken); // persists a just-created shop user / wallet and its currency
		var gamePrice = game.FindPrice(currency);
		if (gamePrice is null)
			return new ErrorResult("GameNotAvailableInCurrency", $"This game is not sold in {currency}.", 404);
		var price = gamePrice.Amount;

		if (gamePrice.IsFree)
		{
			var freeOrder = Order.Create(userId, gameId, price, gamePrice.Currency, OrderStatus.Succeeded);
			await dbContext.Orders.AddAsync(freeOrder, cancellationToken);
			await libraryService.GrantAccessToGame(userId, gameId, freeOrder.Id, cancellationToken);
			return Results.Ok(new BuyGame.Result(freeOrder.Id, CheckoutUrl: null));
		}

		if (request.Body.PaymentMethod == BuyGame.PaymentMethods.Wallet)
		{
			// Charge, order, history entry and library entry are saved all-or-nothing
			await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

			var walletOrder = Order.Create(userId, gameId, price, gamePrice.Currency, OrderStatus.Succeeded);

			if (!await walletService.TryCharge(userId, price, gamePrice.Currency, walletOrder.Id, cancellationToken))
				return new ErrorResult("InsufficientWalletFunds", "You don't have enough funds in your wallet to buy this game - top up or pay with Stripe instead.", 400);

			await dbContext.Orders.AddAsync(walletOrder, cancellationToken);
			await libraryService.GrantAccessToGame(userId, gameId, walletOrder.Id, cancellationToken);
			await transaction.CommitAsync(cancellationToken);

			return Results.Ok(new BuyGame.Result(walletOrder.Id, CheckoutUrl: null));
		}

		var order = Order.Create(userId, gameId, price, gamePrice.Currency, OrderStatus.Created);

		var session = await paymentsProvider.CreateCheckoutSession(new CheckoutRequest(
			userId,
			ProductId: game.Id.ToString(),
			ProductName: game.Title,
			price,
			gamePrice.Currency,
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