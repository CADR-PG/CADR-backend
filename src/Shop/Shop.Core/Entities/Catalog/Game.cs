using Shared.ValueObjects;
using Shop.Core.Entities.Funds;
using Shop.Core.Services;

namespace Shop.Core.Entities.Catalog;

public class Game
{
	public Guid Id { get; init; }
	required public string Title { get; init; }
	required public string Description { get; init; }

	// One price per currency (PLN / EUR / USD), set by the author. A game is offered only in the currencies it has a price in.
	public ICollection<Price> Prices { get; init; } = [];
	public UserId AuthorId { get; init; }
	public DateTime CreatedAt { get; init; }
	public DateTime? UpdatedAt { get; init; }
	public int AgeRestriction { get; init; }
	public GameStates State { get; set; }
	public Guid? ActiveVersionId { get; set; }

	public ICollection<Discount> Discounts { get; } = [];
	public ICollection<Genre> Genres { get; } = [];
	public ICollection<Review> Reviews { get; } = [];
	public ICollection<GameVersion> Versions { get; } = []; // opisy tego co sie zmienilo i odniesienia do poszczegolnych wersji gry

	/// <summary>Price in <paramref name="currency"/>, or <c>null</c> when the author did not set one - the game is then not sold in that currency.</summary>
	public Price? FindPrice(string currency)
		=> Prices.FirstOrDefault(price => WalletCurrencies.AreSame(price.Currency, currency));

	/// <summary>Adds or changes the price in <paramref name="currency"/>.</summary>
	public void SetPrice(string currency, long amount)
	{
		var price = Prices.FirstOrDefault(price => WalletCurrencies.AreSame(price.Currency, currency));
		if (price is null)
		{
			Prices.Add(Price.Create(Id, currency, amount));
			return;
		}

		price.Amount = amount;
		price.ValidFrom = DateTimeOffset.UtcNow;
		price.StripePriceId = null; // a Stripe price is immutable - a new one is needed for the new amount
	}

	/// <param name="amount">Base price in PLN (minor units).</param>
	/// <param name="currency">Currency of <paramref name="amount"/> - PLN.</param>
	/// <param name="otherPrices">Optional prices in other currencies (EUR / USD), minor units.</param>
	public static Game Create(string title, string description, long amount, string currency, int ageRestriction, GameStates state, UserId authorId,
		IReadOnlyDictionary<string, long>? otherPrices = null)
	{
		var id = Guid.NewGuid();
		var game = new Game
		{
			Id = id,
			Title = title,
			Description = description,
			Prices = [Price.Create(id, currency, amount)],
			CreatedAt = DateTime.UtcNow,
			UpdatedAt = DateTime.UtcNow,
			AgeRestriction = ageRestriction,
			State = state,
			AuthorId = authorId
		};

		foreach (var (otherCurrency, otherAmount) in otherPrices ?? new Dictionary<string, long>())
			game.SetPrice(otherCurrency, otherAmount);

		return game;
	}
}