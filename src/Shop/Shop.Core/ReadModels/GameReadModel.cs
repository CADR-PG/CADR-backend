using Shop.Core.Entities.Catalog;
using Shop.Core.Entities.Funds;
using Shop.Core.Services;
using System.Linq.Expressions;

namespace Shop.Core.ReadModels;

internal sealed class GameReadModel
{
	public required Guid Id { get; init; }
	public required string Title { get; init; }
	public required string Description { get; init; }

	// Price in the viewer's wallet currency - games without a price in it are not listed
	public required decimal Amount { get; init; }
	public required string Currency { get; init; }
	public required int AgeRestriction { get; init; }
	public required GameStates State { get; init; }
	public required Guid? ActiveVersionId { get; init; }

	/// <summary>Games that have a price in <paramref name="currency"/> - only those are offered to a viewer with that wallet currency.</summary>
	public static Expression<Func<Game, bool>> HasPriceIn(string currency)
		=> game => game.Prices.Any(price => price.Currency == currency);

	/// <param name="currency">Wallet currency of the viewer. Use together with <see cref="HasPriceIn"/>.</param>
	public static Expression<Func<Game, GameReadModel>> Projection(string currency) => game => new()
	{
		Id = game.Id,
		Title = game.Title,
		Description = game.Description,
		Amount = game.Prices
			.Where(price => price.Currency == currency)
			.Select(price => price.Amount)
			.First() / Price.MinorUnitsPerUnit,
		Currency = currency,
		AgeRestriction = game.AgeRestriction,
		State = game.State,
		ActiveVersionId = game.ActiveVersionId
	};

	public static GameReadModel From(Game game, string currency) => Projection(currency).Compile()(game);
}