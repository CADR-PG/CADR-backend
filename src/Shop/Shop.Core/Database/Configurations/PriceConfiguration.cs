using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Shop.Core.Entities.Catalog;
using Shop.Core.Entities.Funds;

namespace Shop.Core.Database.Configurations;

internal sealed class PriceConfiguration : IEntityTypeConfiguration<Price>
{
	public void Configure(EntityTypeBuilder<Price> builder)
	{
		builder.ToTable("Prices", table =>
		{
			table.HasCheckConstraint("CK_Prices_Currency_Allowed", "\"Currency\" IN ('PLN', 'EUR', 'USD')");
			table.HasCheckConstraint("CK_Prices_Amount_NonNegative", "\"Amount\" >= 0");
		});

		// One price per game and currency
		builder.HasKey(price => new { price.GameId, price.Currency });

		builder.HasOne<Game>()
			.WithMany(game => game.Prices)
			.HasForeignKey(price => price.GameId)
			.OnDelete(DeleteBehavior.Cascade);

		builder.Property(price => price.Amount).IsRequired();
		builder.Property(price => price.Currency).IsRequired().HasMaxLength(3);
		builder.Property(price => price.ValidFrom).IsRequired();
	}
}