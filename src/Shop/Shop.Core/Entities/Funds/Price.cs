namespace Shop.Core.Entities.Funds;

/// <summary>Price of a game in one currency. A game has at most one price per currency (key: GameId + Currency).</summary>
public class Price
{
	public const decimal MinorUnitsPerUnit = 100m;

	public Guid GameId { get; init; }

	public long Amount { get; set; }

	// ISO 4217 code, upper case: PLN / EUR / USD
	public required string Currency { get; init; }
	public DateTimeOffset ValidFrom { get; set; }
	public string? StripePriceId { get; set; }

	public bool IsFree => Amount == 0;

	public static Price Create(Guid gameId, string currency, long amount) => new()
	{
		GameId = gameId,
		Currency = currency.ToUpperInvariant(),
		Amount = amount,
		ValidFrom = DateTimeOffset.UtcNow,
	};
}