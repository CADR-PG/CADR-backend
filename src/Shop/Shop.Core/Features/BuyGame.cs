using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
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

internal readonly record struct BuyGame(
	[FromBody] BuyGame.Data Body,
	CurrentUser CurrentUser,
	[FromServices] ShopDbContext DbContext,
	[FromServices] LibraryService LibraryService,
	[FromServices] WalletService WalletService,
	[FromServices] WalletCurrencyService WalletCurrencyService,
	[FromServices] IPaymentsProvider PaymentsProvider)
{
	internal record Data(Guid GameId, PaymentMethods PaymentMethod = PaymentMethods.Stripe);

	[JsonConverter(typeof(JsonStringEnumConverter<PaymentMethods>))]
	internal enum PaymentMethods
	{
		Stripe,

		Wallet,
	}

	internal record Result(Guid OrderId, Uri? CheckoutUrl);
}

internal sealed class BuyGameEndpoint : IPostEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Shop;
	public static string Route => "buy-game";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.RequireAuthorization()
		.Produces<BuyGame.Result>()
		.ProducesError(400, "`InsufficientWalletFunds`")
		.ProducesError(401, "`UnauthorizedError")
		.ProducesError(404, "`GameNotFound`, `GameNotAvailableInCurrency`, `NotFoundError`")
		.ProducesError(409, "`GameAlreadyInLibrary`");

	public static async Task<IResult> Handle([AsParameters] BuyGame request, CancellationToken cancellationToken)
	{
		var gameId = request.Body.GameId;
		var userId = request.CurrentUser.Id;

		var game = await request.DbContext.Games.Include(g => g.Prices).FirstOrDefaultAsync(g => g.Id == gameId, cancellationToken);
		var isGameInLibrary = await request.DbContext.LibraryEntries.AnyAsync(l => l.GameId == gameId && l.UserId == userId, cancellationToken);
		if (isGameInLibrary)
			return new ErrorResult("GameAlreadyInLibrary", "This game is already in your library.", 409);
		if (game is null)
			return new ErrorResult("GameNotFound", "Game does not exist.", 404);

		var currency = await request.WalletCurrencyService.Resolve(userId, cancellationToken);
		await request.DbContext.SaveChangesAsync(cancellationToken);
		var gamePrice = game.FindPrice(currency);
		if (gamePrice is null)
			return new ErrorResult("GameNotAvailableInCurrency", $"This game is not sold in {currency}.", 404);
		var price = gamePrice.Amount;

		if (gamePrice.IsFree)
		{
			var freeOrder = Order.Create(userId, gameId, price, gamePrice.Currency, OrderStatus.Succeeded);
			await request.DbContext.Orders.AddAsync(freeOrder, cancellationToken);
			await request.LibraryService.GrantAccessToGame(userId, gameId, freeOrder.Id, cancellationToken);
			return Results.Ok(new BuyGame.Result(freeOrder.Id, CheckoutUrl: null));
		}

		if (request.Body.PaymentMethod == BuyGame.PaymentMethods.Wallet)
		{
			await using var transaction = await request.DbContext.Database.BeginTransactionAsync(cancellationToken);

			var walletOrder = Order.Create(userId, gameId, price, gamePrice.Currency, OrderStatus.Succeeded);

			if (!await request.WalletService.TryCharge(userId, price, gamePrice.Currency, walletOrder.Id, cancellationToken))
				return new ErrorResult("InsufficientWalletFunds", "You don't have enough funds in your wallet to buy this game - top up or pay with Stripe instead.", 400);

			await request.DbContext.Orders.AddAsync(walletOrder, cancellationToken);
			await request.LibraryService.GrantAccessToGame(userId, gameId, walletOrder.Id, cancellationToken);
			await transaction.CommitAsync(cancellationToken);

			return Results.Ok(new BuyGame.Result(walletOrder.Id, CheckoutUrl: null));
		}

		var order = Order.Create(userId, gameId, price, gamePrice.Currency, OrderStatus.Created);

		var session = await request.PaymentsProvider.CreateCheckoutSession(new CheckoutRequest(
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
		await request.DbContext.Orders.AddAsync(order, cancellationToken);
		await request.DbContext.SaveChangesAsync(cancellationToken);

		return Results.Ok(new BuyGame.Result(order.Id, session.Url));
	}
}