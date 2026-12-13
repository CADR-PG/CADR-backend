using Shared.ValueObjects;

namespace Shop.Core.Entities.Payments;

public class Transactions
{
	public Guid TransactionId { get; init; }
	public Guid WalletId { get; init; }
	public UserId UserId { get; init; }

	public Guid? OrderId { get; init; }

	public long Amount { get; init; }

	public required string Currency { get; init; }
	public TransactionTypes TransactionType { get; init; }
	public DateTime TransactionDate { get; init; }

	public static Transactions TopUp(Guid walletId, UserId userId, Guid orderId, long amount, string currency)
		=> Create(walletId, userId, orderId, amount, currency, TransactionTypes.TopUp);

	public static Transactions Purchase(Guid walletId, UserId userId, Guid orderId, long amount, string currency)
		=> Create(walletId, userId, orderId, -amount, currency, TransactionTypes.Purchase);

	public static Transactions Refund(Guid walletId, UserId userId, Guid orderId, long amount, string currency)
		=> Create(walletId, userId, orderId, -amount, currency, TransactionTypes.Refund);

	private static Transactions Create(Guid walletId, UserId userId, Guid orderId, long signedAmount, string currency, TransactionTypes type) => new()
	{
		TransactionId = Guid.NewGuid(),
		WalletId = walletId,
		UserId = userId,
		OrderId = orderId,
		Amount = signedAmount,
		Currency = currency.ToUpperInvariant(),
		TransactionType = type,
		TransactionDate = DateTime.UtcNow,
	};
}