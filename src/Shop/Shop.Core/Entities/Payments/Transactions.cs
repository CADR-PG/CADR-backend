using Shared.ValueObjects;

namespace Shop.Core.Entities.Payments;

/// <summary>
/// One entry in the wallet history (append-only ledger). Every change of <see cref="Wallets.Ballance"/>
/// is saved together with a transaction, so the balance always equals the sum of the wallet's transactions.
/// </summary>
public class Transactions
{
	public Guid TransactionId { get; init; }
	public Guid WalletId { get; init; }
	public UserId UserId { get; init; }

	// Order that caused the change; null only for the opening balance created by the migration
	public Guid? OrderId { get; init; }

	// Signed amount in minor units: positive = money in (top-up), negative = money out (purchase)
	public long Amount { get; init; }

	// ISO 4217 code of Amount (PLN / EUR / USD) - always the wallet's currency
	public required string Currency { get; init; }
	public TransactionTypes TransactionType { get; init; }
	public DateTime TransactionDate { get; init; }

	public static Transactions TopUp(Guid walletId, UserId userId, Guid orderId, long amount, string currency)
		=> Create(walletId, userId, orderId, amount, currency, TransactionTypes.TopUp);

	public static Transactions Purchase(Guid walletId, UserId userId, Guid orderId, long amount, string currency)
		=> Create(walletId, userId, orderId, -amount, currency, TransactionTypes.Purchase);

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