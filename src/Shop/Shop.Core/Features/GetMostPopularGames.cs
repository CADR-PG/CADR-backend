using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shared.Endpoints;
using Shared.Endpoints.Requests;
using Shared.Endpoints.Results;
using Shared.Services;
using Shop.Core.Database;
using Shop.Core.Entities.Catalog;
using Shop.Core.ReadModels;
using Shop.Core.Services;

namespace Shop.Core.Features;

internal readonly record struct GetMostPopularGames(
	CurrentUser CurrentUser,
	[FromServices] ShopDbContext DbContext,
	[FromServices] WalletCurrencyService WalletCurrencyService);

internal sealed class GetMostPopularGamesEndpoint : IGetEndpoint
{
	public static EndpointGroup Group => EndpointGroups.Shop;
	public static string Route => "get-most-popular-games";

	public static void Configure(RouteHandlerBuilder endpoint) => endpoint
		.RequireAuthorization()
		.Produces<OffsetPaginated<GameShopCardReadModel>>(200)
		.ProducesError(401, "`UnauthorizedError`");

	public static async Task<IResult> Handle([AsParameters] GetMostPopularGames request, CancellationToken cancellationToken)
	{
		var currency = await request.WalletCurrencyService.Resolve(request.CurrentUser.Id, cancellationToken);
		var since = DateTime.UtcNow.AddDays(-7);

		var topPlaysQuery = request.DbContext.GamePlays
			.Where(p => p.LastPlayedAt >= since)
			.Where(p => request.DbContext.Prices.Any(price => price.GameId == p.GameId && price.Currency == currency))
			.GroupBy(p => p.GameId)
			.Select(g => new { GameId = g.Key, PlaysCount = g.Count() })
			.OrderByDescending(x => x.PlaysCount)
			.ThenBy(x => x.GameId);

		var topPlaysPage = await OffsetPaginated.Create(topPlaysQuery, pageSize: 10, cancellationToken: cancellationToken);

		var gameIds = topPlaysPage.Items.Select(x => x.GameId).ToList();
		if (gameIds.Count == 0)
		{
			var randomGames = await request.DbContext.Games
				.Include(g => g.Prices)
				.Where(g => g.State == GameStates.Published)
				.Where(GameReadModel.HasPriceIn(currency))
				.OrderBy(_ => EF.Functions.Random())
				.Take(10)
				.ToListAsync(cancellationToken);

			var randomCards = randomGames
				.Select(g => GameShopCardReadModel.From(g, g.FindPrice(currency)!, 0))
				.ToList();

			return Results.Ok(new OffsetPaginated<GameShopCardReadModel>(randomCards, randomCards.Count, 1, 10));
		}
		var games = await request.DbContext.Games
			.Include(g => g.Prices)
			.Where(g => gameIds.Contains(g.Id))
			.ToDictionaryAsync(g => g.Id, cancellationToken);

		var mostPopularGames = topPlaysPage.Items
			.Where(x => games.TryGetValue(x.GameId, out var game) && game.FindPrice(currency) is not null)
			.Select(x => GameShopCardReadModel.From(games[x.GameId], games[x.GameId].FindPrice(currency)!, x.PlaysCount))
			.ToList();

		var paginatedPopularGames = new OffsetPaginated<GameShopCardReadModel>(
			mostPopularGames,
			topPlaysPage.TotalCount,
			topPlaysPage.PageNumber,
			topPlaysPage.PageSize);

		return Results.Ok(paginatedPopularGames);
	}
}