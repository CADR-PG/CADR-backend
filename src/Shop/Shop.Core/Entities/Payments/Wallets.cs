using Shared.ValueObjects;
using Shop.Core.Entities.Payments;

namespace Shop.Core.Entities.Payments;

public class Wallets
{
	public Guid Id { get; init; }
	public UserId UserId { get; init; }
	// In minor units. Changed only by WalletService (atomic SQL update + history entry), never set directly.
	public long Ballance { get; init; }
	public ICollection<Transactions> Transactions { get; init; } = [];

	public static Wallets Create(UserId userId) => new() { Id = Guid.NewGuid(), UserId = userId, Ballance = 0 };
}