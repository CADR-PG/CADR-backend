using Shop.Core.Entities.Catalog;
using Shop.Core.Entities.Funds;

namespace Shop.Core.ReadModels;

internal sealed class GameShopCardReadModel
{
	public required Guid GameId { get; init; }
	public required string Title { get; init; }

	// Price in the viewer's wallet currency - games without a price in it are not listed
	public required decimal Amount { get; init; }
	public required string Currency { get; init; }
	public required int PlaysCount { get; init; }

	/// <param name="game">The game.</param>
	/// <param name="price">Its price in the viewer's wallet currency.</param>
	/// <param name="playsCount">Plays in the last 7 days.</param>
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