using Shared.ValueObjects;
using Shop.Entities.Payments;

namespace Shop.Entities.Payments;

public class Wallets
{
	public Guid Id { get; init; }
	public UserId UserId { get; init; }
	public long Ballance { get; init; }
	public ICollection<Transactions> Transactions { get; init; } = [];

	public static Wallets Create(UserId userId) => new() { Id = Guid.NewGuid(), UserId = userId, Ballance = 0 };
}