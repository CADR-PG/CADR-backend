using Shared.ValueObjects;
using Shop.Entities.Catalog;
using Shop.Entities.Shopping.Order;

namespace Shop.Entities.Library;

public class LibraryEntry
{
	public Guid Id { get; init; }
	public UserId UserId { get; init; }
	public Guid GameId { get; init; }
	public Game Game { get; set; } = null!;
	public Guid OrderId { get; init; }
	public Order Order { get; set; } = null!;
	public DateTime AcquiredAt { get; init; }
}