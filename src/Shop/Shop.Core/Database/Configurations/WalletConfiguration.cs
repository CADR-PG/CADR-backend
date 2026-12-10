using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Shop.Core.Entities.Payments;
using Shop.Core.Entities.Users;

namespace Shop.Core.Database.Configurations;

internal sealed class WalletConfiguration : IEntityTypeConfiguration<Wallets>
{
	public void Configure(EntityTypeBuilder<Wallets> builder)
	{
		// The database itself rejects a negative balance, whatever code or query tries to write it
		builder.ToTable(table => table.HasCheckConstraint("CK_Wallets_Ballance_NonNegative", "\"Ballance\" >= 0"));

		builder.HasKey(wallet => wallet.Id);
		builder.Property(wallet => wallet.Id).ValueGeneratedOnAdd();

		builder.Property(wallet => wallet.UserId).IsRequired();
		builder.HasIndex(wallet => wallet.UserId).IsUnique();

		builder.Property(wallet => wallet.Ballance).IsRequired();

		builder.HasOne<ShopUser>()
			.WithOne()
			.HasForeignKey<Wallets>(wallet => wallet.UserId)
			.OnDelete(DeleteBehavior.Cascade);

		builder.HasMany(wallet => wallet.Transactions)
			.WithOne()
			.HasForeignKey(transaction => transaction.WalletId)
			.OnDelete(DeleteBehavior.Cascade);
	}
}

internal sealed class WalletTransactionConfiguration : IEntityTypeConfiguration<Transactions>
{
	public void Configure(EntityTypeBuilder<Transactions> builder)
	{
		builder.ToTable("WalletTransactions", table =>
		{
			// Purchases take money out, everything else puts money in
			table.HasCheckConstraint("CK_WalletTransactions_AmountSign",
				"(\"TransactionType\" = 'Purchase' AND \"Amount\" < 0) OR (\"TransactionType\" <> 'Purchase' AND \"Amount\" > 0)");
			table.HasCheckConstraint("CK_WalletTransactions_Currency_Allowed", "\"Currency\" IN ('PLN', 'EUR', 'USD')");
		});

		builder.Property(transaction => transaction.Currency).IsRequired().HasMaxLength(3);

		builder.HasKey(transaction => transaction.TransactionId);
		builder.Property(transaction => transaction.TransactionType).HasConversion<string>().HasMaxLength(32);

		// One order can change the wallet only once per type - a duplicated Stripe event cannot credit twice
		builder.HasIndex(transaction => new { transaction.OrderId, transaction.TransactionType }).IsUnique();
		builder.HasIndex(transaction => transaction.WalletId);
	}
}