using Shared.ValueObjects;
using Shop.Core.Services;

namespace Shop.Core.Entities.Shopping.Order;

public class Order
{
	public Guid Id { get; init; }
	public UserId UserId { get; init; }
	public Guid? GameId { get; init; }

	public long Amount { get; init; }

	public string? Currency { get; init; }
	public OrderStatus Status { get; set; }

	public string? CheckoutSessionId { get; set; }

	public DateTime CreatedAt { get; init; }

	public static Order Create(UserId userId, Guid gameId, long amount, string currency, OrderStatus status) => new()
	{
		Id = Guid.NewGuid(),
		UserId = userId,
		GameId = gameId,
		Amount = amount,
		Currency = currency,
		Status = status,
		CreatedAt = DateTime.UtcNow,
	};

	// Order without a game - paid amount is credited to the user's wallet
	public static Order CreateWalletTopUp(UserId userId, long amount, string currency) => new()
	{
		Id = Guid.NewGuid(),
		UserId = userId,
		GameId = null,
		Amount = amount,
		Currency = currency,
		Status = OrderStatus.Created,
		CreatedAt = DateTime.UtcNow,
	};

	public bool IsWalletTopUp => GameId is null;
}