using Shop.Core.Entities.Catalog;
using Shop.Core.Entities.Funds;

namespace Shop.Core.ReadModels;

internal sealed class GameShopCardReadModel
{
	public required Guid GameId { get; init; }
	public required string Title { get; init; }

	public required decimal Amount { get; init; }
	public required string Currency { get; init; }
	public required int PlaysCount { get; init; }

	public static GameShopCardReadModel From(Game game, Price price, int playsCount)
	{
		return new()
		{
			GameId = game.Id,
			Title = game.Title,
			Amount = price.Amount / Price.MinorUnitsPerUnit,
			Currency = price.Currency,
			PlaysCount = playsCount
		};
	}
}