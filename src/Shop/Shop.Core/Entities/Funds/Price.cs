
using Shop.Core.Entities.Catalog;

namespace Shop.Core.Entities.Funds;

public class Price
{
	public const decimal MinorUnitsPerUnit = 100m;

	public Guid GameId { get; init; }

	public long Amount { get; init; }
	public required string Currency { get; init; }
	public DateTimeOffset ValidFrom { get; init; }
	public string? StripePriceId { get; set; }

	public bool IsFree => Amount == 0;
}