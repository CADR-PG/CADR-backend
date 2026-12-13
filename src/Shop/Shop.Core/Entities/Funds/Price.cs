namespace Shop.Core.Entities.Funds;

public class Price
{
	public const decimal MinorUnitsPerUnit = 100m;

	public Guid GameId { get; init; }

	public long Amount { get; set; }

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