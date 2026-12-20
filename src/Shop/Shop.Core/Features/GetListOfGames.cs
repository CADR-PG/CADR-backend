using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Shared.Services;
using Shop.Core.Database;
using Shop.Core.Entities.Catalog;
using Shop.Core.ReadModels;
using Shop.Core.Services;

namespace Shop.Core.Features;

internal readonly record struct GetListOfGames(
	CurrentUser CurrentUser,
	[FromServices] ShopDbContext DbContext,
	[FromServices] WalletCurrencyService WalletCurrencyService);

internal sealed class GetListOfGamesEndpoint : IGetEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Shop;
	public static string Route => "games-list";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.RequireAuthorization()
		.ProducesError(401, "UnauthorizedError");

	public static async Task<IResult> Handle([AsParameters] GetListOfGames request, CancellationToken cancellationToken)
	{
		var currency = await request.WalletCurrencyService.Resolve(request.CurrentUser.Id, cancellationToken);

		var gamesList = request.DbContext.Games
			.Where(x => x.State == GameStates.Published)
			.Where(GameReadModel.HasPriceIn(currency))
			.Select(GameReadModel.Projection(currency));
		var paginatedListOfGames = await OffsetPaginated.Create(gamesList, cancellationToken: cancellationToken);
		return Results.Ok(paginatedListOfGames);
	}
}