using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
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

internal record struct GetMostPopularGames(CurrentUser CurrentUser) : IHttpRequest;

internal sealed class GetMostPopularGamesEndpoint : IEndpoint
{
	public static void Register(IEndpointRouteBuilder endpoints) =>
		endpoints.MapGet<GetMostPopularGames, GetMostPopularGamesHandler>("get-most-popular-games")
			.RequireAuthorization()
			.Produces<OffsetPaginated<GameShopCardReadModel>>(200)
			.ProducesError(401, "`UnauthorizedError`");
}

internal sealed class GetMostPopularGamesHandler(ShopDbContext dbContext, WalletCurrencyService walletCurrencyService) : IHttpRequestHandler<GetMostPopularGames>
{
	public async Task<IResult> Handle(GetMostPopularGames request, CancellationToken cancellationToken)
	{
		// Only games with a price in the viewer's wallet currency are listed, priced in that currency
		var currency = await walletCurrencyService.Resolve(request.CurrentUser.Id, cancellationToken);
		var since = DateTime.UtcNow.AddDays(-7);

		var topPlaysQuery = dbContext.GamePlays
			.Where(p => p.LastPlayedAt >= since)
			// Filtered before paging, so the page and its total count contain only games sold in this currency
			.Where(p => dbContext.Prices.Any(price => price.GameId == p.GameId && price.Currency == currency))
			.GroupBy(p => p.GameId)
			.Select(g => new { GameId = g.Key, PlaysCount = g.Count() })
			.OrderByDescending(x => x.PlaysCount)
			.ThenBy(x => x.GameId);

		var topPlaysPage = await OffsetPaginated.Create(topPlaysQuery, pageSize: 10, cancellationToken: cancellationToken);

		var gameIds = topPlaysPage.Items.Select(x => x.GameId).ToList();
		if (gameIds.Count == 0)
		{
			var randomGames = await dbContext.Games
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
		var games = await dbContext.Games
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