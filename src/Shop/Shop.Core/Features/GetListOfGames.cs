using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Shared.Services;
using Shop.Core.Database;
using Shop.Core.Entities.Catalog;
using Shop.Core.ReadModels;
using Shop.Core.Services;

namespace Shop.Core.Features;

internal record struct GetListOfGames(CurrentUser CurrentUser) : IHttpRequest;

internal sealed class GetListOfGamesEndpoint : IEndpoint
{
	public static void Register(IEndpointRouteBuilder endpoints) =>
		endpoints.MapGet<GetListOfGames, GetListOfGamesHandler>("games-list")
			.RequireAuthorization()
			.ProducesError(401, "UnauthorizedError");
}

internal sealed class GetListOfGamesHandler(
	ShopDbContext dbContext,
	WalletCurrencyService walletCurrencyService
) : IHttpRequestHandler<GetListOfGames>
{
	public async Task<IResult> Handle(GetListOfGames request, CancellationToken cancellationToken)
	{
		// Only games with a price in the viewer's wallet currency are listed, priced in that currency
		var currency = await walletCurrencyService.Resolve(request.CurrentUser.Id, cancellationToken);

		var gamesList = dbContext.Games
			.Where(x => x.State == GameStates.Published)
			.Where(GameReadModel.HasPriceIn(currency))
			.Select(GameReadModel.Projection(currency));
		var paginatedListOfGames = await OffsetPaginated.Create(gamesList, cancellationToken: cancellationToken);
		return Results.Ok(paginatedListOfGames);
	}
}