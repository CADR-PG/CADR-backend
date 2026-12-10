using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Shared.Endpoints.Validation;
using Shop.Core.Database;
using Shop.Core.Services;

namespace Shop.Core.Features;

internal sealed record SetGamePrices(
	[FromBody] SetGamePrices.Data Body,
	CurrentUser CurrentUser,
	[FromRoute] Guid GameId) : IHttpRequest
{
	// Minor units (e.g. 1199 = 11.99). A null amount leaves that price unchanged.
	internal record Data(long? AmountPln, long? AmountEur, long? AmountUsd);

	internal record Result(Guid GameId, IReadOnlyDictionary<string, decimal> Prices);
}

internal sealed class SetGamePricesEndpoint : IEndpoint
{
	public static void Register(IEndpointRouteBuilder endpoints) => endpoints
		.MapPost<SetGamePrices, SetGamePricesHandler>("{GameId}/prices")
		.Produces<SetGamePrices.Result>()
		.AddValidation<SetGamePrices.Data>()
		.RequireAuthorization()
		.ProducesError(401, "`UnauthorizedError`")
		.ProducesError(403, "`NotGameAuthor`")
		.ProducesError(404, "`GameNotFound`");
}

/// <summary>Lets the author of a game set its price in PLN, EUR and USD.</summary>
internal sealed class SetGamePricesHandler(ShopDbContext dbContext) : IHttpRequestHandler<SetGamePrices>
{
	public async Task<IResult> Handle(SetGamePrices request, CancellationToken cancellationToken)
	{
		var game = await dbContext.Games
			.Include(game => game.Prices)
			.FirstOrDefaultAsync(game => game.Id == request.GameId, cancellationToken);

		if (game is null)
			return new ErrorResult("GameNotFound", "Game does not exist.", 404);
		if (game.AuthorId != request.CurrentUser.Id)
			return new ErrorResult("NotGameAuthor", "Only the author can change the prices of a game.", 403);

		var (amountPln, amountEur, amountUsd) = request.Body;
		if (amountPln is { } pln) game.SetPrice(WalletCurrencies.Pln, pln);
		if (amountEur is { } eur) game.SetPrice(WalletCurrencies.Eur, eur);
		if (amountUsd is { } usd) game.SetPrice(WalletCurrencies.Usd, usd);

		await dbContext.SaveChangesAsync(cancellationToken);

		var prices = game.Prices.ToDictionary(price => price.Currency, price => price.Amount / Entities.Funds.Price.MinorUnitsPerUnit);
		return Results.Ok(new SetGamePrices.Result(game.Id, prices));
	}
}

internal sealed class SetGamePricesValidator : AbstractValidator<SetGamePrices.Data>
{
	public SetGamePricesValidator()
	{
		RuleFor(x => x.AmountPln).GreaterThanOrEqualTo(0);
		RuleFor(x => x.AmountEur).GreaterThanOrEqualTo(0);
		RuleFor(x => x.AmountUsd).GreaterThanOrEqualTo(0);
	}
}